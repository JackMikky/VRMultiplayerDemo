# ARCH_technical-specs — 底座联机架构、场景流转与多团队边界

> 记录 `VR_MultiplayDemo` 的 `Assets/VRMPAssets/` 底座架构与 5 个业务团队的边界关系。

---

## Rules

> Hard constraints. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| 严禁底座逆向依赖业务团队 | `VRMPAssets`（`VRMP.asmdef`）只提供联机、玩家、通用 XR 交互组件与切场景能力，不得引用 `Team_*` 具体逻辑 |
| 场景切换必须经由 `NetworkSceneManager` | 全员同步切场景须走 `NetworkSceneManager` + `WarpController` 淡入淡出协议，禁止各业务脚本私自调用 `SceneManager.LoadScene` 导致联机掉线 |
| 严禁直接修改官方示例目录 | `Assets/Samples/` 与 `Assets/UnityTechnologies/` 视为只读参考 |

---

## Reference

### 1. 联机底座现状（`Assets/VRMPAssets/Scripts/Network/`）

| Manager | Script | Current Reality |
|---------|--------|-----------------|
| 全局联机管理 | `NetworkManagers/XRINetworkGameManager.cs` (763 行) | 维护 `BindableEnum<ConnectionState>`、`m_CurrentPlayerIDs` 与 LAN 直连入口（`HostConnection()`、`JoinLocalConnection()`、`GetLocalIPAddress()`）。 |
| NGO 入口 | `NetworkManagers/NetworkManagerVRMultiplayer.cs` | 继承 `NetworkManager`，销毁时调用 `XRINetworkGameManager.Instance.Disconnect()`。 |
| 会话管理 | `NetworkManagers/SessionManager.cs` (433 行) | 封装 `Unity.Services.Multiplayer`（`DistributedAuthority` 与 `LocalOnly`），`SetupLocalTransport()` 内创建 `m_LocalTransport` 的逻辑被注释。 |
| 认证与语音 | `AuthenticationManager.cs` & `VoiceChatManager.cs` | **UGS 匿名认证与 Vivox 语音逻辑已被完整注释关闭**（`Authenticate()`/`IsAuthenticated()` 恒返回 `false`），项目实际运行在局域网 IP 直连模式。 |
| 联机切场景 | `NetworkManagers/NetworkSceneManager.cs` (274 行) | 经 `StartFadeOutOnClientsClientRpc` → `RequestLoadSceneServerRpc` → `NetworkManager.SceneManager.LoadScene` → `ClientSceneLoadedServerRpc` → `StartFadeInOnClientsClientRpc` 完成全员同步加载与黑屏过渡。 |
| 玩家化身同步 | `NetworkPlayer/XRINetworkPlayer.cs` (486 行) & `XRHandPoseReplicator.cs` (606 行) | 同步名称、颜色、平台、静音；`IsOwner` 在 `LateUpdate` 将 `XROrigin` 头手位姿同步至网络化身，隐藏本地网络手模型；支持手势追踪/手柄切换与 3 档手部姿态精度同步。 |

### 2. 多团队程序集与联机现状总览

| Module | `.asmdef` | Networking Scope | Known Coupling / Gaps |
|--------|-----------|------------------|-----------------------|
| `VRMPAssets` | `VRMP.asmdef` (`XRMultiplayer`) | 完整 NGO（大厅、玩家、抓取、物理、MiniGame 射击；`TicTacToeGameManager` 为单机） | `Local/LocalManager.cs` 反向耦合了 `Team_Prevention` UI；`ShootingGameManager`/`LocalManager` 错放在全局命名空间 |
| `Team_Construction` | `PXR.Construction.Runtime` / `Editor` + `cfaz.offaxiscamera.*` | 仅 `BackgroundChangeLever` & `ScaleField` 走 NGO；`Twin` 沙盘与 `Portal` 纯本地 | `BackgroundChangeLever` 复制了 `NetworkXRLever` |
| `Team_Defence` | 无（`Assembly-CSharp`） | **纯单机实现（零 NGO 代码）** | `GameManager`/`NPCManager` 用 `DontDestroyOnLoad`；`NetworkSceneManager.SceneListEnum` 暂缺 `Defence` |
| `Team_Manufacturing` | 无（`Assembly-CSharp`） | `ManufacturingManager`/`AssemblyManager`/`AssemblyParts` 使用 ServerRpc/ClientRpc；`OperatorLever` 复制自 `NetworkXRLever` | `AssemblyParts` 的 `NetworkVariable` 只写不读；`OperatorLever` 错在 `XRMultiplayer` 命名空间 |
| `Team_Medical` | 无（`Assembly-CSharp`） | 仅 `NetworkSimpleXRSlider` 使用 `NetworkVariable<float>`；`FirstEvent`~`FourthEvent`、`Tex3DSectionController`、`changeobject` 全本地 | 滑块未复用 `VRMPAssets` 的 `NetworkedSlider` |
| `Team_Prevention` | 无（`Assembly-CSharp`） | 仅 `NetworkScoreManager`（由 `PreventionScoreBootstrap` 生成）同步分数与日志；道具拾取/特效/瞬移纯本地 | `MainPlayer` 与 `PlayerInfo` 新旧两套玩家类分裂导致扣分链路断层 |

---

## Edge Cases & `STUBBORN_FACT`

> STUBBORN_FACT: 项目已将默认联机流程改造为局域网 IP 直连（`LobbyUI` 提供 4 段 IP 输入/历史列表），`AuthenticationManager` 与 `VoiceChatManager` 的 UGS/Vivox 代码被刻意注释保留而非删除。

- **已知底座致命风险**：
  - `NetworkSceneManager.LoadSceneByID` 第 115 行在 `targetScene == null` 的 `else` 分支访问 `targetScene.Value.sceneName`，将抛出 `InvalidOperationException`。
  - `XRINetworkGameManager.HostConnection()`（L644）与 `Awake()`（L262/266/269）对 `hostIP`/`testText` 缺少空引用检查。
  - `Assets/Editor/SpawnAreaInspector.cs`（L367）在全局命名空间重复定义了 `ColliderType`，与 `XRMultiplayer.MiniGames.ColliderType` 重名。
- **业务团队联机规划与状态**：
  - **`Team_Defence`**：下一步明确开发计划为**接入 NGO 网络同步**（需同步解决 `DontDestroyOnLoad` 残留、`OutlineRendererFeature` 多人抢占及 `SceneListEnum` 缺项问题）。
  - **`Team_Construction` / `Team_Manufacturing` / `Team_Medical` / `Team_Prevention`**：原负责开发成员已离队，现状意图暂无法确认；当前**维持现状、记录问题在案，待后续实际拓展对应场景时再统一决策改造**。
- **场景序列化待核验（仅影响底座检查）**：`SessionManager` 序列化字段 `m_SessionType` 在 `Entrance` / `Lobby` 场景预制体中是否已固定配置为 `LocalOnly`。

---

*v1.2.2 — 2026-12-09*
