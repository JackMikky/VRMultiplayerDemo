# REF_developer-reference — Developer reference tables

> Reference only. Rules live in `GUIDE_developer.md`.

---

## Reference

### Naming Conventions

| Type | Rule | Do | Don't |
|------|------|----|-------|
| Functions | `camelCase`, verb + noun | `getItemById`, `fetchSchema` | `doStuff`, `thing` |
| Variables | intent first, avoid generic names | `itemList`, `configData` | `data`, `tmp` |
| Booleans | prefix `is` / `has` / `can` / `should` | `isValid`, `hasItems` | `flag`, `state` |
| Event handlers | prefix `handle` + target + event | `handleSubmitClick`, `handleFilterChange` | `onClick`, `clickHandler` |
| Async functions | action-oriented, name what is fetched or saved | `fetchItemList`, `saveUserSettings` | `getData`, `loadStuff` |
| Data objects | context + subject + type | `UserAuthInfo`, `systemStateMap` | `payload`, `thingObject` |
| Files (logic) | responsibility-first, use role suffix when useful | `storage-manager.ts`, `board-renderer.ts` | `utils.ts`, `misc.ts` |

> **Unity C# & NGO 补充惯例**：
> - C# 公共方法/属性使用 `PascalCase`；私有序列化字段多使用 `m_` 前缀（`VRMPAssets`）或 `_` / `camelCase`（各业务团队），新代码应在单一模块内保持一致。
> - NGO RPC 方法明确使用 `...ServerRpc` / `...ClientRpc` 或 `[Rpc(SendTo.*)]` 属性后缀 `...Rpc`。

### Commands

| Command | Purpose |
|---------|---------|
| `unity command script recompile` | Local development — C# 修改后触发运行中的 Unity Editor 重新编译 |
| `unity command test run` | Run tests — 通过 `unity-pipeline` 运行测试 |
| `unity command console status` | Verify build/compile — 检查 Unity Console 编译状态与运行时异常 |
| `Assets/Editor/EditorUtils/BuildIncrementer/BuildIdIncrementer.cs` | Version sync — 构建号递增工具 |

### Version

| Item | Detail |
|------|--------|
| Source of truth | `ProjectSettings/ProjectSettings.asset` (`bundleVersion: 1.2.2`) |
| Bump command | `[UNVERIFIED — 请确认构建时是否自动触发 BuildIdIncrementer.cs 或手动更新 bundleVersion]` |
| Files auto-updated | `ProjectSettings/ProjectSettings.asset` |

### Build Settings 场景与团队模块速查表

| # | Scene Path | Module / Assembly | Namespace |
|---|------------|-------------------|-----------|
| 0 | `Assets/Scenes/Entrance.unity` | `VRMPAssets` (`VRMP.asmdef`) | `XRMultiplayer` |
| 1 | `Assets/Scenes/Lobby.unity` | `VRMPAssets` (`VRMP.asmdef`) | `XRMultiplayer` |
| 2 | `Assets/Team_Manufacturing/Scenes/Manufacturing.unity` | `Team_Manufacturing` (`Assembly-CSharp`) | `Manufacturing`（`OperatorLever` 误在 `XRMultiplayer`） |
| 3 | `Assets/Team_Medical/Scene/Medical.unity` | `Team_Medical` (`Assembly-CSharp`) | 全局命名空间 |
| 4 | `Assets/Team_Construction/Construction.unity` | `Team_Construction` (`PXR.Construction.*`) | `PXR.Construction.Runtime` / `CFaz.OffAxisCamera` |
| 5 | `Assets/Team_Prevention/Scene/Prevention_Basic.unity` | `Team_Prevention` (`Assembly-CSharp`) | 混用 `Assets.Team_Prevention.Script` 与全局 |
| 6 | `Assets/Team_Defence/Scenes/Defence.unity` | `Team_Defence` (`Assembly-CSharp`) | 全局命名空间 + `TeamDefence.Appearance` / `TeamDefence.PlayerWeapons`（注：`NetworkSceneManager.SceneListEnum` 暂缺该项） |

---

*v1.2.2 — 2026-12-13*
