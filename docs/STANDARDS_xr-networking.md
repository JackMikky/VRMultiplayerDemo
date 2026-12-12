# STANDARDS_xr-networking — XR, NGO & VR Rendering specifications for VR_MultiplayDemo

---

## Rules

> Hard constraints for this domain. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| No magic numbers | 交互吸附阈值、RPC 同步频率、所有权交还延迟等参数必须通过 `[SerializeField]` 或常量类管理，避免内联魔数 |
| 统一网络交互底座 | 可抓取/可悬浮的网络交互物体必须继承 `NetworkBaseInteractable` 或 `NetworkPhysicsInteractable`，利用 `NetworkVariable<bool> m_IsInteracting` 防止多端抢夺 |
| 所有权变更与 RPC 对齐 | 调用方发起跨端状态变更时，若方法要求 `IsOwner`，调用入口必须先走 `[Rpc(SendTo.Owner)]` 或 `[ServerRpc(RequireOwnership = false)]`，严禁跨端静默失效 |
| 新加入客户端状态可恢复 | 任何持久化场景状态（拉杆、开关、已装配零件、得分）必须通过 `NetworkVariable` + `OnValueChanged`（并在 `OnNetworkSpawn` 读一次初值）同步，不能仅靠一次性 RPC |
| VR 渲染兼容要求 | URP 自定义 `ScriptableRendererFeature` 必须兼容 RenderGraph 与非 RenderGraph 路径，且渲染目标需考虑 Single-Pass Instanced Stereo（`depthSlice = -1`） |

---

## XR & NGO Component Reference

### Network Interaction Primitives (`Assets/VRMPAssets/Scripts/Network/`)

| Component | Script | Sync Mechanism / Purpose |
|-----------|--------|--------------------------|
| 网络基础交互物 | `NetworkBaseInteractable` | `IXRSelectFilter`/`IXRHoverFilter`；抓起切所有权至抓取者，松手延迟交还 Server，带防假死检测协程 |
| 网络物理交互物 | `NetworkPhysicsInteractable` | 抓起禁用 `ClientNetworkTransform` 降抖动，松手算 3 帧平均速度抛出；支持碰撞速度差请求所有权 |
| 网络插槽 | `NetworkSocketInteractor` | 生成后延迟 0.5s 启用防止初始化误吸；Despawn 重置槽内物理 |
| 网络控件（杆/旋钮/滑块/UI） | `NetworkXRLever`, `NetworkXRKnob`, `NetworkedSlider`, `NetworkedButton`, `NetworkedToggle`, `NetworkedDropdown` | `NetworkVariable` + `Owner`/`Everyone` RPC；赋值前暂摘事件防回环 |

### XR Rig & Player Sync (`Assets/VRMPAssets/Scripts/Network/NetworkPlayer/`)

| Component | Purpose | Key Notes |
|-----------|---------|-----------|
| `XRINetworkPlayer` | 同步玩家名称、颜色、平台、静音；`LateUpdate` 镜像本地 `XROrigin` 头手位姿 | 本地玩家隐藏自身网络手模型 `m_handsObjects` |
| `XRHandPoseReplicator` | 监听 `XRInputModalityManager` 在手势追踪与手柄间切换 | 支持 3 档精度同步（全关节/5 指弯曲/3 通道弯曲） |

---

## Edge Cases

- **XR Rig 硬编码依赖风险（`[UNVERIFIED]`）**：`Team_Prevention`（`ItemSelectionPhaseManager`、`PlayerAttacher`、`MoveSceneButtonManager`）硬编码按字符串 `"XR Origin Hands (XR Rig) MP Template Variant Customized"` 查找场景 Rig，修改 Lobby/Entrance 预制体名称会导致整模块失效。
- **单实例 URP Outline 抢占**：`Team_Defence` 的 `OutlineRendererFeature` 全局仅维护单个 `m_CurrentOwner` 与 `OutlineObjects` 数组，XR 双手 Hover 不同目标时会互相覆盖。

---

*v1.2.2 — 2026-12-09*
