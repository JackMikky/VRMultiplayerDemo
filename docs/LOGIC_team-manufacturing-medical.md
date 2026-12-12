# LOGIC_team-manufacturing-medical — 制造装配与医疗剖切逻辑

> 覆盖 `Assets/Team_Manufacturing/`（主要处于 `Manufacturing` 命名空间）与 `Assets/Team_Medical/`（全部处于全局命名空间）。

---

## Rules

> Hard constraints. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| 装配槽位类型与尺寸双匹配 | `Team_Manufacturing` 吸附条件必须同时校验距离 `< 0.2f`、目标槽位未占用，以及 `Type` 与 `Size` 完全一致 |
| 禁止复制通用网络控件 | `OperatorLever`（`Manufacturing`）与 `NetworkSimpleXRSlider`（`Medical`）分别重复实现了 `NetworkXRLever` / `NetworkedSlider`，后续新控件必须回归 `VRMPAssets` 基类 |
| 禁止暴力禁用组件 | `Team_Medical` 固定物体时不得遍历禁用所有 `MonoBehaviour`，须精确目标组件以免误杀 `XRGrabInteractable` 与 `NetworkBehaviour` |

---

## Reference

### 1. `Team_Manufacturing` — 协作零件装配流水线

| Script | Base | Responsibility |
|--------|------|----------------|
| `ManufacturingManager` | `NetworkBehaviour` | `OnNetworkSpawn()` 时触发 `AssemblyManager.Init()`。 |
| `AssemblyManager` | `NetworkBehaviour` | 维护 `AssemblyPartsList` 与 `GuidePartsList`；Server 端校验松手零件匹配后吸附对齐、置 `isKinematic = true` 并销毁 `Collider`，广播 `OnReleaseRpc`，按 `GuideParts.AssemblyTargetId` 检查装配进度、播放粒子/音效与 UI 计时。 |
| `AssemblyParts` | `NetworkBehaviour` | 监听 `XRGrabInteractable` 抓起/松手（抓起设 `isTrigger = true`，松手调 `OnReleaseServerRpc`）。 |
| `GuideParts` | `NetworkBehaviour` | 向上遍历父节点 Tag `"AssemblyTarget_X"` 解析并缓存 `AssemblyTargetId`。 |
| `Network/OperatorLever` | `NetworkBehaviour` | 错置于 `XRMultiplayer` 命名空间，功能与 `VRMPAssets/NetworkXRLever` 重复。 |

### 2. `Team_Medical` — 3D 剖切与顺序操作事件

| Script | Base | Responsibility |
|--------|------|----------------|
| `NetworkSimpleXRSlider` | `NetworkBehaviour` | 抓取时通过 `RequestOwnershipServerRpc` 获取所有权，Owner 沿 `localAxis` 计算 `[0, 1]` 写入 `NetworkVariable<float> value`，全端同步手柄位置。 |
| `Tex3DSectionController` | `MonoBehaviour`（本地） | `Update()` 轮询 3 个 `NetworkSimpleXRSlider`（`minXSlider`、`maxXSlider`、`maxYSlider`），经 `MaterialPropertyBlock` 更新子物体 Shader 属性 `_MinX`、`_MaxX`、`_MinY`、`_MaxY`（Z 轴代码已注释）。 |
| `FirstEvent` ~ `FourthEvent` | `MonoBehaviour`（本地） | 通过 `OnTriggerEnter` 比对 `allowedPartner`（及 `FourthEvent` 中的 `Box`）后播音效、切换显隐、挂载父节点或冻结刚体（`ThirdEvent` 硬编码 `y -= 2` / `y += 2`）。 |
| `changeobject` | `MonoBehaviour`（本地） | 切换 `table` 与 `VHFCT` 模型显示状态。 |

---

## Edge Cases & 已知问题

- **`Team_Manufacturing` 问题清单**：
  - `AssemblyManager.OnRelease`（L129-130）未校验 `FindIndex` 返回 `-1`，未命中将抛出 `ArgumentOutOfRangeException`。
  - `AssemblyParts` 声明的 `ConnectGuidePartsIndexNetwork`、`IsKinematicNetwork`、`initialPosition` 等 `NetworkVariable` **只写不读**，新加入/重连客户端无法恢复已装配状态；位置同步依赖物体额外挂载的 `NetworkTransform`（`[UNVERIFIED]`）；`elapsedTime` 在各自客户端本地累加可能不一致。
  - 文件 `AssemlyPartsType.cs`、`AssemlyPartsSize.cs` 存在拼写错误（漏 `b`）。
- **`Team_Medical` 问题清单**：
  - `changeobject.cs` 第 10 行方法名误写为小写 `void awake()`，初始化逻辑永远不执行。
  - `SecondEvent`（L70-77）与 `FourthEvent`（L104-111）的 `DisableMovers` 无差别将物体上所有非自身 `MonoBehaviour` 设为 `enabled = false`。
  - `NetworkSimpleXRSlider.Update()`（L59）在 Ownership 到达前的帧里会强制把 `handle` 拉回旧网络值，导致抓取瞬间抖动。
  - `Tex3DSectionController.cs` 含有 Shift-JIS 乱码注释。
- **状态待定记录（原开发成员已离队）**：`Team_Medical` 的 `FirstEvent`~`FourthEvent` 与 `Tex3DSectionController` 是否需要改造成多人状态同步，以及 `AssemblyParts` 预制体是否均挂载了 `NetworkTransform` 目前无法确认；**暂保持现状记录在案，待后续拓展对应场景时再评估处理**。

---

*v1.2.2 — 2026-12-09*
