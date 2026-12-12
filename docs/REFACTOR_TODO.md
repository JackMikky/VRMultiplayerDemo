# Refactor TODO — VR_MultiplayDemo

> Working note for current refactoring tasks. Canonical rules: [GUIDE_developer.md](GUIDE_developer.md).

---

## ✅ Phase 1: 历史基线
- [x] `Team_Construction` 拆分为 `PXR.Construction.Runtime` / `Editor` 程序集（Done）
- [x] `Team_Defence` 新增 `SuspectMark` 嫌疑标记与 `NPCJudgmentManager` 泰瑟枪仲裁系统（Done）
- [x] `Team_Defence` 完成 State / Behavior 职责解耦与共享 SO 无状态化改造（`AttackContext` / `MoveContext` / `NavLinkContext` + EditMode 测试覆盖）（Done）

---

## 🚀 Phase 2: 现阶段重点 — `Team_Defence` 联网准备与底座修复

Objective: 优先修复底座已知必现异常，并为 `Team_Defence` 下一步接入 NGO 网络同步清理生命周期与渲染前置障碍。

- [ ] **1. P0 — 底座 `VRMPAssets` 阻塞性修复**
  - [ ] 修复 `NetworkSceneManager.LoadSceneByID` 空值分支访问 `.Value` 引发 `InvalidOperationException`；在 `SceneListEnum` 补齐 `Defence`
  - [ ] 为 `XRINetworkGameManager` (`hostIP`/`testText`) 补齐空引用判空
- [ ] **2. P1 — `Team_Defence` 接入 NGO 网络同步（已确认下一步目标）**
  - [ ] 规划并改造 NPC 状态、嫌疑标记（`SuspectMarkManager`）、泰瑟枪命中仲裁（`NPCJudgmentManager`）、武器/容器预约（`SceneItemManager`）及胜负结算为 NGO 多人同步
  - [ ] 前置清理：移除 `GameManager` / `NPCManager` 不必要的 `DontDestroyOnLoad`，避免 `Lobby` 反复切换残留；修复 `OutlineRendererFeature` 多人/双手 Hover 抢占问题
  - [ ] 为 `Team_Defence` 补建独立 `.asmdef` 与命名空间，消除全局命名冲突（同时处理 `SpawnAreaInspector.cs` 全局 `ColliderType` 重名）

---

## 🧊 On Hold / Backlog（待场景拓展时再决策 — 原开发成员已离队）
- [ ] **待拓展时评估：非 `Defence` 团队模块的 Bug 修复与联机化**
  - `Team_Construction`：修复 `TwinObjectPrimary.Update()` 每帧 `AddListener` 泄漏、`ScaleField` 所有权冲突与 `PortalController.OnDestroy` 判空；核实 `TwinObjectPrimary` 多人同步需求
  - `Team_Prevention`：统一 `MainPlayer` 与旧版 `PlayerInfo` 分裂（`ItemEffectTrigger` / `ItemResetButtonManager` 迁移），解除 `LocalManager.cs` 反向耦合与 `PlayerAttacher.OnDestroy` 判空
  - `Team_Manufacturing`：修复 `AssemblyManager.OnRelease` `-1` 越界与 `AssemblyParts` 只写不读 `NetworkVariable`；将 `OperatorLever` 迁回复用 `NetworkXRLever`
  - `Team_Medical`：修复 `changeobject.awake()` 大小写错误、`DisableMovers` 暴力禁用组件及 `NetworkSimpleXRSlider` 抓取抖动；评估多人同步改造
- [ ] 为其余团队补建 `.asmdef` 边界并拆分超 400 行核心大文件（共 20 个，重点包括 `ItemSelectionPhaseManager.cs` 985 行、`NetworkBaseInteractable.cs` 899 行、`ItemSpawner.cs` 882 行、`XRINetworkGameManager.cs` 763 行等）
- [ ] 将 `Tex3DSectionController.cs` 与 `MainPlayer.cs` 的 Shift-JIS 乱码注释统一转码为 UTF-8
- [ ] 统一修复历史目录/文件名/API 拼写错误（`Potal`、`PostProsessingScripts`、`PenTrailDestoryer`、`MoveSceneButtonManagerr`、`AssemlyPartsType/Size`、`ScriptableIAttackBehavior`、`PolicePatrolingState`、`CItizenConstants` 等）
- [ ] 更新或清理 `Assets/Team_Prevention/Docs/` 下已严重漂移的 3 份日语文档

---

## Safety & Verification
1. Zero-Loss Refactor Protocol: No behavioral changes allowed.
2. Test before and after every major edit (`unity command test run`).
3. Build/recompile must pass (`unity command script recompile` & `unity command console status`) before commit.
