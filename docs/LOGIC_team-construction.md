# LOGIC_team-construction — 孪生沙盘、离轴传送门与场景缩放逻辑

> 覆盖 `Assets/Team_Construction/`（`PXR.Construction.Runtime`、`PXR.Construction.Editor` 与 `ThirdParty/OffAxisCamera-main`）。

---

## Rules

> Hard constraints. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| 传送门朝向约束 | `PortalController` 传送坐标变换当前仅支持绕 Y 轴旋转的门框（源码 L199 明确注释约定） |
| 程序集边界保留 | `Team_Construction` 拥有独立的 `PXR.Construction.Runtime` / `Editor` `.asmdef`，新增代码必须归属 `PXR.Construction.*` 命名空间 |

---

## Reference

### 1. 微缩沙盘与 1:1 孪生同步（`Runtime/Twin/`）

| Component | Script | Responsibility |
|-----------|--------|----------------|
| 沙盘父容器 | `TwinFieldBase` → `TwinFieldPrimary` / `TwinFieldSecondary` | 管理子物体集合，将主沙盘中物体的局部坐标与旋转通过 `MirroringRequest` 委托实时映射到副场景对应物体。 |
| 孪生子物体 | `TwinObjectBase` → `TwinObjectPrimary` / `TwinObjectSecondary` | 在 `LateUpdate()` 平滑采样移动与角速度；物体静止（`< 0.0001`）且位于碰撞区内时显示副场景模型，开始移动时隐藏。 |
| 外观切换器 | `ViewObjectController` + `ViewObjectAssets` (SO) | 切换多套预设模型/外观（`Editor/TwinObjectPrimaryGUI.cs` 提供 `SetView(0..4)` 调试按钮）。 |

### 2. 双端视口传送门（`Runtime/Potal/` + `OffAxisCamera`）

* `PortalManager` 初始化配对的 `portalAlpha` 与 `portalBeta`（`PortalController`）。
* **离轴透视渲染**：每帧计算玩家头部 `targetTransform` 相对当前门框的位置偏移，更新对侧门上的 `CFaz.OffAxisCamera.OffAxisCamera.PointOfViewLocal`，动态计算非对称视锥体（`Matrix4x4.Frustum` + `worldToCameraMatrix`）并输出到动态 `RenderTexture` 绑定至门材质 `_BaseMap`。
* **传送触发**：当玩家中心穿过门框范围（`IsPointWithinPortalFrame` 且前后侧 `dot` 符号翻转）时，调用 XRI `TeleportationProvider.QueueTeleportRequest`。

### 3. 编辑/模拟尺度切换（`BackgroundChangeLever` & `ScaleField`）

* `BackgroundChangeLever`（`NetworkBehaviour`）：复制改造自 `VRMPAssets/NetworkXRLever`，拨动拉杆时经 `[Rpc(SendTo.Owner)]` → `[Rpc(SendTo.Everyone)]` 同步状态、切换背景与音效并调用 `scaleField.ToggleSimulate(newValue)`。
* `ScaleField`（`NetworkBehaviour`）：在微缩编辑区（`editorField`）与 1:1 模拟区（`simulatorField`）间切换父物体位置/缩放，并开关子物体 `XRGrabInteractable` 与 `editorRoomItems`。

---

## Edge Cases & 已知问题

- **致命/高优先级 Bug**：
  - `TwinObjectPrimary.Update()`（L23）每帧调用 `XRGrabInteractable.deactivated.AddListener(...)`，存在严重事件重复注册与内存泄漏。
  - `BackgroundChangeLever.LeverChangedOwnerRpc` 在 Lever Owner 端调用 `scaleField.ToggleSimulate`，而 `ScaleField.ToggleSimulate`（L77）校验 `if (!IsOwner) return;`；若两物体 `OwnerClientId` 不一致会静默失效。
  - `ScaleField.ToggleSimulateClientRpc` 直接修改子物体 `transform.parent = this.transform`，若子物体含 `NetworkObject` 在 NGO 中会报错。
  - `PortalController.OnDestroy` 未判空直接 `renderTexture.Release()`。
- **结构/规范问题**：`PortalController` 与 `PortalManager` 将 `#if UNITY_EDITOR` `CustomEditor` 内嵌于运行时文件；目录名 `Potal/` 与字段 `OnObjectStoped` / `inCollderChildren` / `OnChildStoped` 存在拼写错误。
- **状态待定记录（原开发成员已离队）**：`TwinObjectPrimary` 在多人模式下是否通过在预制体上挂载 `NetworkPhysicsInteractable` 实现位置同步，以及 `BackgroundChangeLever` 与 `ScaleField` 的所有权预期目前无法确认；**暂保持现状记录在案，待后续继续拓展该场景时再统一评估修复**。

---

*v1.2.2 — 2026-12-09*
