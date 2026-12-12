# LOGIC_team-prevention — 防灾教育、道具交互与多人计分逻辑

> 覆盖 `Assets/Team_Prevention/`（无 `.asmdef`，混用 `Assets.Team_Prevention.Script` 与全局命名空间）。**注意**：原 `Assets/Team_Prevention/Docs/` 下 3 份日语文档已与代码严重漂移，应以本文档为准。

---

## Rules

> Hard constraints. AI must follow unconditionally.

| Rule | Detail |
|------|--------|
| 以 `MainPlayer` 替代 `PlayerInfo`（待合拢） | 新流程与网络计分板均挂载在 `MainPlayer` 上，严禁新增对旧版 `PlayerInfo` 的依赖，应尽快将残余引用迁移至 `MainPlayer` |
| 禁止继续依赖特定 XR Rig 名字 | 新增逻辑避免使用 `GameObject.Find("XR Origin Hands (XR Rig) MP Template Variant Customized")`，应通过 `PlayerAttacher` 或序列化注入 |
| 防止局部特效被误认为全员同步 | 当前除 `NetworkScoreManager` 外，道具拾取、场景特效与瞬移均为纯本地执行，设计多人关卡时须明确此边界 |

---

## Reference

### 1. 道具数据与核心交互流

| Script | Responsibility | Drift vs Legacy Japanese Docs |
|--------|----------------|-------------------------------|
| `ItemData` (SO) + `ItemDataHolder` + `ItemProperty` | 存储名称、图标、正确使用点 `CorrectUseSpotId`、分值、`ItemEffectType`、目标名与 `SpawnMode` 位姿偏移。 | 旧文档称 `Icon` 为 `Sprite`；**代码实际类型为 `Texture2D`**。 |
| `ItemSelectionPhaseManager` (985 行) | 管理道具选择阶段与背包（上限 5 个）：监听 `XRGrabInteractable.selectEntered/selectExited`，在 `LateUpdate` 判断距离手柄 `< 0.02f` 时收入背包；支持 UI 上下选择、Remove 退回及 SpotId 锁定。 | 旧文档称“在 `Update` 用距离 `0.1f` 触碰拾取”，已改为基于 XRI 事件 + `0.02f` 吸附。 |
| `MainPlayer` (611 行) vs `PlayerInfo` (483 行) | 通过头部位姿检测 `Phase1Object`/`Phase2Object`/`Phase3Object` 更新 `currentSpotId`，管理 `CurrentHP`、道具使用判分。`MainPlayer` 额外接入了 `NetworkScoreManager`。 | 旧文档全篇仅提及 `PlayerInfo`，未覆盖后新增的 `MainPlayer`。 |
| `PlayerAttacher` (256 行) | 仅在 `Prevention_Basic` 场景生效，通过 `GameObject.Find` 绑定 XR Rig 手/头/UI 给 `MainPlayer`/`ItemSelectionPhaseManager`/`ItemBoxComponent`，并调用 `LocalManager.Instance.SetLocalPreventionInvisibility(true)`。 | — |

### 2. 道具生成、灾害特效与多人计分

* **`ItemUseSpawner`（624 行）**：按 `FollowHand`、`FollowBody`（按名称查找身体挂点如腰部）、`WorldFixed` 三种模式从场景拷贝道具并注入 Interactor。
* **`ItemEffectTrigger`（731 行） & `SpotEffectController`（347 行）**：支持抓取后按 Trigger 或延迟自动触发（`_autoStartAfterActivated`），播放粒子/音效/子 `IEffectPlayer`（如 `ToggleGameObjectEffectPlayer`），经静态字典 `_spotControllers` 驱动对应 `spotId` 的火势/烟雾/帆/水流缩放或显隐，然后调用玩家扣分/记录并自毁。
* **`UI/ItemBoxComponent`（753 行）**：基于 UI Toolkit（`UIDocument`、`ListView`）的并行背包面板，目前仍被 `MainPlayer`/`PlayerInfo`/`ItemEffectTrigger` 读取其中的 `currentSpotId`。
* **`MultiScore/PreventionScoreBootstrap` & `NetworkScoreManager`（249 行，`NetworkBehaviour`）**：Server 生成后接收各客户端 `SendScoreToServerRpc` 上报的血量（作分数）与 `usedInfo` 日志，自动对重名玩家追加 `" (2)"` 消歧，并通过 `SyncAllScoresClientRpc` 刷新 `MainPlayer.PlayerScoreText`。
* **编辑器工具**：`Script/Editor/SyncHierarchyItems_ItemData.cs` 自动为 `"Items"` 子物体生成 `ItemData` 资产与挂载 `ItemDataHolder`；`MoveSceneButtonManagerr.cs`（类名 `MoveSceneButtonManager`）实现本地坐标瞬移；`ResultHandler.cs` 为 6 行空类。

---

## Edge Cases & `STUBBORN_FACT`

> STUBBORN_FACT: 存在严重的新旧玩家模型分裂 — `ItemSelectionPhaseManager`、`PlayerAttacher`、`ItemBoxComponent` 已切换至 `MainPlayer`（对接 `NetworkScoreManager`），但 `ItemEffectTrigger`（L113/651）与 `ItemResetButtonManager`（L12）**仍绑定旧版 `PlayerInfo`**，导致通过 `ItemEffectTrigger` 触发使用与扣血时，分数变更无法同步到 `MainPlayer` 和多人计分板。

- **已知问题与脆弱点**：
  - `PlayerAttacher.OnDestroy` 未判空直接调用 `LocalManager.Instance.SetLocalPreventionInvisibility(false)`，切场景销毁顺序不确定时易抛 `NullReferenceException`。
  - `ItemResetButtonManager` 内部定义了同名内部类 `ItemData`，易与外部 `ItemData`（ScriptableObject）混淆。
  - `MainPlayer.cs` 存在 Shift-JIS 编码损坏的乱码注释；`MoveSceneButtonManagerr.cs` 文件名拼写多余 `r`。
- **状态待定记录（原开发成员已离队）**：
  - `ItemEffectTrigger` 与 `ItemResetButtonManager` 绑定旧 `PlayerInfo` 的分裂问题，以及 `UI/ItemBoxComponent` 与 `"Canvas (Body-locked UI)"` 两套 UI 并存的历史意图，因原开发成员离队无法追溯；**暂保持现状记录在案，待后续继续拓展该场景时再统一收拢至 `MainPlayer` 并处理兼容问题**。

---

*v1.2.2 — 2026-12-09*
