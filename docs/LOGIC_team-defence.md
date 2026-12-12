# LOGIC_team-defence — 安保关卡、NPC 状态机与嫌疑标记逻辑

> 覆盖 `Assets/Team_Defence/`（当前全部处于全局命名空间，无独立 `.asmdef`，纯单机实现）。

---

## Rules

> Hard constraints. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| 行为配置资产化 | NPC 各状态逻辑通过继承 `ScriptableBehaviorBase`（SO）驱动，避免在状态类内硬编码单一巡逻/逃跑路径 |
| 状态与行为职责隔离 | `IState` 仅负责状态生命周期与转换裁决（`Behaviors/` 内禁止调用 `ChangeToState` 或 `TargetDistanceCheckAndTransition`）；共享 SO 不持有跨 NPC 可变运行时状态，每实例上下文由 `AttackContext` / `MoveContext` / `NavLinkContext` 承载 |
| 容器与武器排他预约 | NPC 取用场景物品或搜索容器前，必须通过 `SceneItemManager` 进行 `Reserve` / `Release`，防止多个 NPC 争抢同一目标 |
| 胜负判定入口唯一 | 击中/逮捕判定经 `NPCJudgmentManager` 仲裁；全刺客被捕（`wasCaptured: true`）触发 `GameManager.PlayerWin()`，刺客死亡（`wasCaptured: false`）不计为被捕胜利，VIP 死亡触发 `GameManager.EndGame()` |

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
* **行为策略集与动画（`Behaviors/`、`Animations/`）**：`ScriptableBehaviorBase` 派生移动（`PatrolPingPong`/`Sequential`/`Random`、`Wandering`、`Approaching`、`Rushing`，基于 `MoveContext`）、待机、攻击（`AssassinFlexibleAttackBehavior` 基于 `AttackContext` 管理连发计时与武器显隐）、恐慌（逃离/随机）、拾取（`CitizenItemPickupBehavior` / `AssassinWeaponPickupBehavior`，后者基于 `AssassinPersonalityProfile` 与 `WeightedRandomSelector` 对不重复武器类别执行加权随机选容器与选武器）、放置（`ScriptableItemPlaceBehavior` / `CitizenItemPlaceBehavior`）、安放炸弹、受交互（对 `Camera.main` 做判空保护）、撤离、NavLink 跳跃（`AssassinJumpNavLinkBehavior` 基于 `NavLinkContext` 持有协程句柄）；通过 `AnimationConstants.InteractPoseIndex`（`0` 蹲下 / `1` 站立）切换 `Generated/` 下的 `StandingRummage.anim`、`StandingPlace.anim`、`CrouchPlace.anim` 等动作。

### 3. 装备、容器、标记与描边

* **装备与容器（`Equipment/`、`Item/SearchableObject/`）**：`ItemObject` + `ScriptableEquipmentBase` 派生枪械（射线检测 + 恐慌广播）、近战与炸弹（`TimedBomb`/`Grenade` 范围伤害 + 恐慌）；`SearchableObject` 支持 `SearchableHeightType`（`Low` / `Standing` / `AutoByHeight`）区分蹲/站交互姿态，提供碰撞体表面最近点寻路与边缘范围判定以适配大型容器，并在可用武器查询中排除 `IsPlanted == true` 的已启动炸弹；`SceneItemManager` 提供加权容器预约（`TryReserveWeightedSearchableObjectWithWeapon`）、排他放置预约（`TryReserveRandomSearchableObjectForPlacement` 支持 `excludedSearchable` 优先避开源容器且支持空容器），并在 `NPCBase.Die` 时调用 `ReleaseAllReservations` 释放预约。
* **逮捕与标记（`Combat/`、`SuspectMark/`）**：`NPCJudgmentManager` 处理泰瑟枪命中仲裁（`SuspectArrested` / `VictoryConditionMet` / `InnocentHit`）；`SuspectMarkInteractor` 基于 XRI 射线长按充能，在 `SuspectMarkManager` 管理上限 5 个、30 秒自动过期的头顶标记。
* **URP VR 描边（`OutlineEffect/`、`XRHoverOutlineProxy`）**：`OutlineRendererFeature` + `OutlineRenderPass` 同时实现 RenderGraph 与非 RenderGraph 路径，通过 `depthSlice = -1` 适配 VR Single-Pass Instanced。

---

## Edge Cases & 已知问题

> STUBBORN_FACT: `Team_Defence` 全模块目前为**纯单机本地实现**（零 `NetworkBehaviour` / RPC 代码）；`NPCJudgmentManager.cs` 与 `SuspectMarkManager.cs` 明确记录联网改造尚未开始。

- **已知 Bug 与架构隐患**：
  - `GameManager` 与 `NPCManager` 使用了 `DontDestroyOnLoad`，从 `Lobby` 反复进出 `Defence` 场景会产生残留或引用丢失。
  - `OutlineRendererFeature` 全局仅有一个 `m_CurrentOwner` 和 `OutlineObjects` 数组，XR 双手同时/交替 Hover 不同物体会相互覆盖。
- **下一步开发计划（已确认）**：
  - **`Team_Defence` 接入 NGO 网络同步**：将当前纯单机的 NPC 状态、嫌疑标记（`SuspectMarkManager`）、泰瑟枪命中仲裁（`NPCJudgmentManager`）、武器/容器预约（`SceneItemManager`）与胜负结算改造为支持多人联机同步，同时在 `NetworkSceneManager.SceneListEnum` 中补齐 `Defence`。
  - 联机化前置必改项：移除 `GameManager` / `NPCManager` 的 `DontDestroyOnLoad`，并修复 `OutlineRendererFeature` 多人/双手 Hover 相互覆盖的问题。

---

*v1.2.2 — 2026-12-12*
