# LOGIC_team-defence — 安保关卡、NPC 状态机与嫌疑标记逻辑

> 覆盖 `Assets/Team_Defence/`（无独立 `.asmdef`；除 `TeamDefence.Appearance` 与 `TeamDefence.PlayerWeapons` 外均处于全局命名空间；NPC/标记/仲裁仍为单机实现，玩家武器层兼容单机与 NGO 双模式）。

---

## Rules

> Hard constraints. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| 行为配置资产化 | NPC 各状态逻辑通过继承 `ScriptableBehaviorBase`（SO）驱动，避免在状态类内硬编码单一巡逻/逃跑路径 |
| 状态与行为职责隔离 | `IState` 仅负责状态生命周期与转换裁决（`Behaviors/` 内禁止调用 `ChangeToState` 或 `TargetDistanceCheckAndTransition`）；共享 SO 不持有跨 NPC 可变运行时状态，每实例上下文由 `AttackContext` / `MoveContext` / `NavLinkContext` 承载 |
| 容器与武器排他预约 | NPC 取用场景物品或搜索容器前，必须通过 `SceneItemManager` 进行 `Reserve` / `Release`，防止多个 NPC 争抢同一目标 |
| 胜负判定入口唯一 | 击中/逮捕判定经 `NPCJudgmentManager` 仲裁；全刺客被捕（`wasCaptured: true`）触发 `GameManager.PlayerWin()`，刺客死亡（`wasCaptured: false`）不计为被捕胜利，VIP 死亡触发 `GameManager.EndGame()` |
| 外观标签解耦与运行期清理 | `NPCAppearanceRandomizer` 仅通过 `AppearancePartTag`（`partId` + `kind`）匹配并开关身体/附件，禁止依赖 `GameObject.name` 硬编码前缀；组件以 `[DefaultExecutionOrder(-100)]` 早于 `NPCBase.Awake` 与 `XRHoverOutlineProxy.Awake` 执行，运行期先 `SetParent(null)` 再 `Destroy` 未选中视觉组及未启用叶子网格；`PolygonCity` 与 `PolygonGeneric` 骨骼/UV 材质不互通，必须按池隔离 |

---

## Reference

### 1. 全局管理与场地生成

| Class | Role |
|-------|------|
| `GameManager` | `DontDestroyOnLoad` 单例，维护 `IsGameRunning`、Start/End/Win UI 与对应 `UnityEvent`。 |
| `NPCManager` | `DontDestroyOnLoad` 单例，注册 4 类 NPC 列表，提供左键点击生成/交互调试（兼容新旧 Input System）、`CatchSuspectInEditor()`（优先经 `NPCJudgmentManager.ReportTaserHit` 逮捕活跃刺客并支持列表回退）及 `BroadcastPanic(pos, radius)` 按距离衰减触发市民恐慌。 |
| `VenueManager` + `AreaZone` + `NPCSpawner` | 定义集合区、加权漫游区、出生区与出口点；按 `assassinSpawnPercentage` 定时生成 NPC 并维护上限（超限让最老市民 `Leave()`）。 |

### 2. 分层状态机与 NPC 角色

* **状态机骨架（`StateMachine/`）**：`StateMachine`（含 `ChangeState(null)` 空防护）、`IState`、`BaseTimedState<T>`、`StateConstant.cs`。
* **基类 `NPCBase`**（396 行，实现 `IDamageable`）：封装 `NavMeshAgent` 与 `NavMeshObstacle` 互斥切换、`SetBoolIfExists` Animator 参数存在性缓存保护、`XRSimpleInteractable.selectEntered` 交互入口、`TakeDamage`/`Die`、头顶 `suspectMark` 生成及 `#if UNITY_EDITOR` Scene 视图状态标签。
* **四大角色**：
  * `AssassinNPC`（10 状态）：巡逻、停留、接近、冲刺、NavLink 跳跃、交互、攻击、找武器、放炸弹、撤离；`OnSetupBehavior` 根据初始持械/炸弹状态切入对应分支；拾取 `TimedBomb`（`BombItemObject`）后经 `AssassinWeaponPickupState` 与 `directPlantInSourceContainerChance` 随机分流为原地安放引爆（播 `IsPlanting` 动画并切 `LeavingState`）或装备转移至新容器（`ResumeAfterWeaponPickup` 切入 `BombPlantState` 且排除 `LastWeaponSourceContainer`）；被逮捕调用 `NPCManager.UnregisterAssassin`（`wasCaptured: true`），死亡时重写 `Die` 退出当前状态并以 `wasCaptured: false` 反注册；`AssassinAttackState` 仅通过抽象 `ScriptableAttackBehavior` 驱动 `AttackContext`，`AssassinInteractedState.Exit` 对称隐藏 Mark 并调用 `InteractedBehavior.Exit`。
  * `CitizenNPC`（9 状态）：分为 `Audience` 与 `Passerby`；支持 `enableItemDecoyActions` 诱饵行为（含 `CitizenItemPickupState` / `CitizenItemPlaceState`，去容器取放 `Normal` 物品并有概率直接离场，干扰玩家判断）；`CitizenAudience.controller` 与 `CitizenPasserby.controller` 补齐 `IsRunning` 奔跑动画过渡。
  * `PoliceNPC`：巡逻、警戒、追捕、停留、交互；`OnInteracted` 记录 `previousState` / `previousEnumState`，经 `FlexibleInteractedBehavior` 计时后在 `PoliceInteractedState` 恢复原状态；巡逻到点判定统一收口在 `PolicePatrolingState`。
  * `VipNPC`：核心保护目标，死亡即判定任务失败。
* **行为策略集与动画（`Behaviors/`、`Animations/`）**：`ScriptableBehaviorBase` 派生移动（`PatrolPingPong`/`Sequential`/`Random`、`Wandering`、`Approaching`、`Rushing`，基于 `MoveContext`）、待机、攻击（`AssassinFlexibleAttackBehavior` 基于 `AttackContext` 管理枪械连发计时、武器显隐及近战延迟结算：`EquipmentCategory.Melee` 触发 `MeleeAttack` 并按 `meleeHitDelay = 0.933f` 对齐 `Standing Torch Melee Attack.fbx` 30fps 第 28 帧结算伤害，中断退出或目标死亡时取消 `MeleeStrikePending`）、恐慌（逃离/随机）、拾取（`CitizenItemPickupBehavior` / `AssassinWeaponPickupBehavior`，后者基于 `AssassinPersonalityProfile` 与 `WeightedRandomSelector` 对不重复武器类别执行加权随机选容器与选武器）、放置（`ScriptableItemPlaceBehavior` / `CitizenItemPlaceBehavior`）、安放炸弹、受交互（对 `Camera.main` 做判空保护）、撤离、NavLink 跳跃（`AssassinJumpNavLinkBehavior` 基于 `NavLinkContext` 持有协程句柄）；`Assassin.controller` 新增 `MeleeAttack` Trigger 与状态（`AnyState -> MeleeAttack -> Idle`，绑定 `Human` Rig 的 `Standing Torch Melee Attack`）；通过 `AnimationConstants.InteractPoseIndex`（`0` 蹲下 / `1` 站立）切换 `Generated/` 下的 `StandingRummage.anim`、`StandingPlace.anim`、`CrouchPlace.anim` 等动作；全部动画剪辑已对齐脚部高度并重建 `Scenes/Defence/` 下三套 NavMesh。

### 3. 装备、容器、标记与描边

* **装备与容器（`Equipment/`、`Item/SearchableObject/`）**：`ItemObject` + `ScriptableEquipmentBase` 派生枪械（射线检测 + 恐慌广播）、近战与炸弹（`TimedBomb`/`Grenade` 范围伤害 + 恐慌），携带 `DangerLevel`（`Safe` / `Suspicious` / `Dangerous`）、`ScanWeight`（默认炸弹 `3f` / 枪械 `2f` / 近战 `1.5f` / 普通 `1f`）、`Icon` 与 `DisplayName`；`SearchableObject` 支持 `SearchableHeightType`（`Low` / `Standing` / `AutoByHeight`）区分蹲/站交互姿态、提供碰撞体表面最近点寻路与边缘范围判定、在可用武器查询中排除 `IsPlanted == true` 的已启动炸弹、提供 `DeleteItem` 安全取消引爆并销毁物品，并维护扫描状态（`IsScanned`、`SetScanned()`、`ResetScanned()`、`OnStateChanged`，默认 `autoResetScannedState = true`、`scanResetDelaySeconds = 45f` 自动过期，打开 `ContainerContentsPanel` 期间暂停倒计时并在重扫时刷新计时）；`SceneItemManager` 提供加权容器预约（`TryReserveWeightedSearchableObjectWithWeapon`）、排他放置预约（`TryReserveRandomSearchableObjectForPlacement` 支持 `excludedSearchable` 优先避开源容器且支持空容器），并在 `NPCBase.Die` 时调用 `ReleaseAllReservations` 释放预约。
* **逮捕与标记（`Combat/`、`SuspectMark/`）**：`NPCJudgmentManager` 处理泰瑟枪命中仲裁（`SuspectArrested` / `VictoryConditionMet` / `InnocentHit`；`ResolveHit` 处标注当前抓捕即胜利仅作测试用，正式玩法改为倒计时结束后结算）；`SuspectMarkInteractor` 基于 XRI 射线长按充能，在 `SuspectMarkManager` 管理上限 5 个、30 秒自动过期的头顶标记。
* **URP VR 描边（`OutlineEffect/`、`XRHoverOutlineProxy`）**：`OutlineRendererFeature` + `OutlineRenderPass` 同时实现 RenderGraph 与非 RenderGraph 路径，通过 `depthSlice = -1` 适配 VR Single-Pass Instanced。`OutlineRenderPass` 直接绘制 `OutlineObjects` 内的全部 `Renderer`（不检查 `activeInHierarchy`），动态切换部件时需脱离层级并销毁隐藏叶子网格。

### 4. 模块化外观随机系统与资产分发（`Appearance/`、`Prefab/Visuals/`、`SOAssetData/Appearance/`）

* **核心组件（命名空间 `TeamDefence.Appearance`）**：
  * `NPCAppearanceModels`：定义 `NPCGender`、`AppearanceAttachmentSlot`（`Hair` / `Headwear` / `Facewear` / `FacialHair`）、`AppearanceBodyEntry`、`AppearanceAttachmentEntry`、`AppearanceVariantPool` 与 `AppearanceSelectionResult`。
  * `NPCAppearanceSelector`：纯 C# 确定性选择器，以固定种子 `System.Random` 驱动 `WeightedRandomSelector`，执行白名单、男性胡须限定与 `hidesHair` 帽子遮发互斥规则。
  * `NPCAppearanceProfile` / `NPCAppearanceRandomizer` / `AppearancePartTag`：`Randomizer` 通过 `appearanceSeed` 应用选中的视觉组、身体、同包 `Alts` 材质与头/面部挂件，并经 `HumanBodyBones.RightHand`（回退 `"Hand_R"`）同步 `itemHoldPoint` / `weaponHoldPoint`。
* **视觉底座与 Profile 映射**：
  * `NPCVisual_PolygonCity.prefab`（9 `Body`）与 `NPCVisual_PolygonGeneric.prefab`（18 `Body` + 27 `Attachment`，含 `Head` 下预挂附件）。
  * `Profile_Civilian.asset`：`CitizenAudience` / `CitizenPasserby` / `Assassin` / `AssassinBoomer` / `AssassinWithGun` 共用（双视觉槽位，剔除 `Prisoner`/`Jumpsuit`/`Peasent`/`Skeleton`/`Robot`/`Space`/`Charred`/`Underwear`，防止外观泄露刺客身份）。
  * `Profile_Police.asset`：`Police` / `Police2`（单槽位 `PolygonCity` 男女警察，固定原版材质 `PolygonCity_01_A`，`Police2` 已补齐 `Police.controller`）。
  * `Profile_VIP.asset`：`VIP`（单槽位 `Character_BusinessMan_Suit` / `Character_BusinessWoman`，`VIP.controller` 已迁至视觉子模型）。
* **第三方资产分发**：`.gitignore` 已忽略 `Assets/Synty/` 与 `Assets/Synty.meta`；团队需导入同一份 `.unitypackage` 保证 `.meta` GUID 一致，且禁止直接修改包内原始文件。

### 5. 玩家武器系统与音频工具（`PlayerWeapons/`、`Audio/`、`SOAssetData/PlayerWeapons/`）

* **三层解耦架构（命名空间 `TeamDefence.PlayerWeapons`）**：
  * **策略配置层（SO，只读无状态）**：`PlayerWeaponDataBase`（冷却、射程、`SinglePress`/`HoldContinuous` 扳机模式、短程瞄准线、充能指示灯配色、开火/冷却空响/就绪音效）→ `RaycastPlayerWeaponSO`（无 GC `RaycastNonAlloc` 检测与自身碰撞体过滤）→ `TaserWeaponSO`（资产 `SOAssetData/PlayerWeapons/TaserGun.asset`：默认 `3s` 冷却、`15m` 射程、`3m` 瞄准线、多段抖动电弧；命中后仅调用 `NPCJudgmentManager.Instance.ReportTaserHit(npc, context.OwnerClientId)`）。
  * **实例状态层（纯 C# Context）**：`PlayerWeaponContext` + `WeaponCooldownTracker` 为每把武器维护独立冷却进度、`RaycastHit[]` 缓冲、自身 `Collider` 过滤列表及 `AudioPitchRandomizer` 缓存。
  * **交互与网络载体层**：`NetworkPlayerInteractable` 继承 `VRMPAssets` 的 `NetworkPhysicsInteractable`，在 `!IsSpawned` 单机状态下跳过底座 RPC 避免空引用，联机 Spawn 后复用所有权锁；`PlayerWeaponController`（`NetworkBehaviour`）驱动 `XRGrabInteractable` 输入、`AimLaser`、`ArcEffect`、`ChargeIndicator` `MaterialPropertyBlock` 变色及 `[Rpc(SendTo.NotMe)]` 远端视觉同步（不注册 `SceneItemManager`，防止 NPC 拾取）。
* **预制体与音频（`Prefab/PlayerItem/TeserGun.prefab`、`Audio/`）**：`TeserGun.prefab` 已移至 `Prefab/PlayerItem/`，配置 `Collision` 双 `BoxCollider`、对齐 `-X` 枪口的 `Attach`/`FirePoint` 并放置于 `Defence.unity`；`Audio/AudioPitchRandomizer.cs` 为 `AudioSource` 提供单次播放随机音高波动（默认 `0.94 ~ 1.06`），`Audio/TeserGun/` 存放泰瑟枪开火、冷却空响与充能就绪音效。

### 6. 手持探测器与容器内容物 UI（`Explorer/`、`SearchableObjectUI/`）

* **手持探测器（`Explorer/`、`Prefab/PlayerItem/Explorer/Explorer.prefab`、`ExplorerModel.prefab`）**：
  * `ExplorerController`（替换旧 `TagDetector`）：长按扳机充能扫描（默认 `holdToScanSeconds = 0.8f`，防误触并伴随青色闪烁与音效），每次扫描消耗 `scanBatteryCost`（默认 `1` 格，重复扫描同样耗电），直接控制 `indicatorMaterial` 的 `_EmissionColor`（绿 `Safe` / 黄 `Mixed` / 红 `Dangerous` / 灭 `None`）并在 `resultDisplaySeconds` 后自动熄灭；预制体 `XRGrabInteractable` 采用 `VelocityTracking` 与 `Rigidbody`（`Interpolate` + `ContinuousDynamic`）保留手持物理碰撞。
  * `ScanDangerEvaluator` + `ScanEvaluationThresholds`：支持旋转定向 `BoxCollider` 重叠扫描范围，过滤自身碰撞体并按容器/NPC/散落物品汇总 `SafeWeight` / `SuspiciousWeight` / `DangerousWeight`，以 `dangerRatio = (DangerousWeight + SuspiciousWeight * 0.5f) / totalWeight` 对照 `mixedDangerThreshold`（默认 `0.2f`）与 `dangerousRatioThreshold`（默认 `0.6f`）判定结果，并同步标记命中的 `SearchableObject` 为 `SetScanned()`。
  * `DetectorBatteryTracker` + `DetectorBatteryViewBase`：纯 C# 电池状态与按 `rechargePercentPerSecond` 自动回充追踪；`DetectorBatteryGaugeView` 驱动 `ExplorerModel` 内的 Filled 电量条、百分比文字与低电量变色，`DetectorBatteryUIView` 兼容分段 UI 显示。
* **容器搜索触发与内容物面板（`ContainerSearchTrigger`、`SearchableObjectUI/`）**：
  * `ContainerSearchTrigger`（替换旧 `SearchableObjectBagDetector`）：按玩家距离切换搜索按钮显隐与面板定位（UI 朝向交由底座 `Billboard` 组件处理），点击通过 `ContainerContentsPanel.GetOrFindInstance()` 单例打开，无需每个容器单独绑定场景面板引用。
  * `ContainerContentsPanel` + `ContainerItemRowUI`（替换旧 `SearchableObjectPanelController` / `ItemRowPanelController`）：场景单例面板，自带标题、滚动列表与右上角关闭按钮，并订阅 `SearchableObject.OnStateChanged` 自动刷新；未扫描时行内显示 `???` 与 `unknownIcon`，已扫描后显示物品 `DisplayName` 与 `Icon`，两种状态下回收按钮（`collectButton`）均保持可用并调用 `SearchableObject.DeleteItem` 销毁物品。

---

## Edge Cases & 已知问题

> STUBBORN_FACT: `Team_Defence` 全模块目前为**纯单机本地实现**（零 `NetworkBehaviour` / RPC 代码）；`NPCJudgmentManager.cs` 与 `SuspectMarkManager.cs` 明确记录联网改造尚未开始。
> （补充现状：新增 `TeamDefence.PlayerWeapons` 的 `NetworkPlayerInteractable` 与 `PlayerWeaponController` 已按单机/NGO 双模式实现并含 `[Rpc(SendTo.NotMe)]`，但 `Defence.unity` 无场景级 `NetworkManager`，NPC/标记/仲裁/容器仍为单机本地。）

- **已知 Bug 与架构隐患**：
  - `GameManager` 与 `NPCManager` 使用了 `DontDestroyOnLoad`，从 `Lobby` 反复进出 `Defence` 场景会产生残留或引用丢失。
  - `OutlineRendererFeature` 全局仅有一个 `m_CurrentOwner` 和 `OutlineObjects` 数组，XR 双手同时/交替 Hover 不同物体会相互覆盖。
- **下一步开发计划（已确认）**：
  - **`Team_Defence` 接入 NGO 网络同步**：将当前纯单机的 NPC 状态、嫌疑标记（`SuspectMarkManager`）、泰瑟枪命中仲裁（`NPCJudgmentManager`）、武器/容器预约（`SceneItemManager`）与胜负结算改造为支持多人联机同步，同时在 `NetworkSceneManager.SceneListEnum` 中补齐 `Defence`；NPC 外观可通过同步 `NPCAppearanceRandomizer.appearanceSeed` 在各端还原一致造型。
  - 联机化前置必改项：移除 `GameManager` / `NPCManager` 的 `DontDestroyOnLoad`，并修复 `OutlineRendererFeature` 多人/双手 Hover 相互覆盖的问题。

---

*v1.2.2 — 2026-12-19*
