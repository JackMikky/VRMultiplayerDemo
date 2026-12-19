# ARCH_documentation-governance — Registry & Loading Guide

---

## Registry & Loading Guide

> **If a file is not here, register it before using it.**

| File | Contains | Must NOT contain | Load when |
|------|----------|-----------------|-----------|
| `AGENTS.md` | Session-critical rules, quick-reference, project metadata | Detailed implementation, full doc content | **Always** |
| `GUIDE_developer.md` | Implementation standards, naming rules, patterns, versioning, pre-commit | Feature-specific logic, data structures | Technical work |
| `ARCH_documentation-governance.md` | System's source of truth for doc management | Implementation content | Managing docs |
| `ARCH_technical-specs.md` | `VRMPAssets` 底座架构、联机/场景切换、各团队程序集与边界总览 | 单个团队内部细枝末节 | Structural / Networking work |
| `STANDARDS_interface.md` | Output formats, API specs, visual/CLI standards, IO rules | Business logic, algorithms | Interface/IO work |
| `STANDARDS_xr-networking.md` | NGO 所有权/RPC 规范、XRI 交互过滤、VR 渲染与通用组件约束 | 具体业务关卡规则 | XR / NGO / Rendering work |
| `REF_developer-reference.md` | Naming examples, lookup tables, layout tables, reference data | Implementation content | Checking conventions / lookup |
| `REF_template.md` | Blank template for creating new doc files | Rules, implementation content | Creating a new doc file |
| `REFACTOR_TODO.md` | Current refactor work plan and targets (P0–P3 优先级清单) | Canonical rules | Refactor planning / Bug triage |
| `LOGIC_team-construction.md` | `Team_Construction` 孪生沙盘（`Twin`）、传送门（`Potal` + `OffAxisCamera`）与缩放拉杆逻辑 | 其他团队逻辑 | `Team_Construction` work |
| `LOGIC_team-defence.md` | `Team_Defence` NPC 状态机、SO 行为、`SearchableObject`、探测器（`Explorer`）、容器内容物 UI、玩家武器系统（`PlayerWeapons`）、泰瑟枪判定与 URP 描边逻辑 | 其他团队逻辑 | `Team_Defence` work |
| `LOGIC_team-manufacturing-medical.md` | `Team_Manufacturing` 装配流水线与 `Team_Medical` 3D 纹理剖切/触发事件逻辑 | 其他团队逻辑 | `Team_Manufacturing` / `Team_Medical` work |
| `LOGIC_team-prevention.md` | `Team_Prevention` 道具选择/使用、灾害 Spot 特效、`MainPlayer` vs `PlayerInfo` 与多人计分板逻辑 | 其他团队逻辑 | `Team_Prevention` work |

### Legacy Team Documents (Existing in `Assets/Team_Prevention/Docs/`)

> 以下为接入 Living Docs 前团队留存的日语文档，存在与当前代码严重漂移的情况；修改 `Team_Prevention` 时请以 [LOGIC_team-prevention.md](LOGIC_team-prevention.md) 为现行依据。

| File | Role | Status / Notes | Load when |
|------|------|----------------|-----------|
| `../Assets/Team_Prevention/Docs/ItemSystem_QuickStart.md` | 道具系统快速配置指南（日语） | 已过时（仍描述旧 `PlayerInfo`、距离拾取与 `Sprite` 图标） | 仅参考历史配置流程 |
| `../Assets/Team_Prevention/Docs/ItemSystem_Guide.md` | 道具系统详细指南（日语） | 已过时（与 `ItemData._icon: Texture2D` 及 `XRGrabInteractable` 事件流不符） | 仅参考历史字段意图 |
| `../Assets/Team_Prevention/Docs/ItemEffectSystem_Guide.md` | 道具效果系统指南（日语） | 部分有效（Spot 特效触发概念有效，但玩家引用仍指旧 `PlayerInfo`） | 查阅特效配置参考 |

### Task → Load mapping

| Task | Load |
|------|------|
| General development | `AGENTS.md` |
| Feature / Logic changes | `AGENTS.md` + `GUIDE_developer.md` + relevant `LOGIC_*.md` |
| Implementation / Standards | + relevant `GUIDE_*.md` |
| Architecture / Data changes | + relevant `ARCH_*.md` |
| Interface / Output changes | + relevant `STANDARDS_*.md` |
| Reference lookup | + relevant `REF_*.md` |
| Refactor planning | `REFACTOR_TODO.md` |
| Documentation management | `ARCH_documentation-governance.md` |
| Reviewing past failures | + relevant `INCIDENT_*.md` |

---

## Canonical Ownership

Use one file as the source of truth for each rule group.

| Area | Canonical file |
|------|----------------|
| Session-critical rules | `AGENTS.md` |
| Implementation standards | `GUIDE_developer.md` |
| Docs registry / load mapping | `ARCH_documentation-governance.md` |
| Base networking / Multi-team architecture | `ARCH_technical-specs.md` |
| XR / NGO / VR rendering standards | `STANDARDS_xr-networking.md` |
| Project-specific logic | `LOGIC_*.md` |

---

## Docs Naming Convention

| Prefix | Scope |
|--------|-------|
| `GUIDE_` | Implementation rules and standards |
| `ARCH_` | System architecture, data flow, structure |
| `LOGIC_` | Feature behavior, algorithms, business rules |
| `STANDARDS_` | Interface specs, output formats, visuals |
| `REF_` | Reference tables, constants, lookup data |
| `INCIDENT_` | Incident post-mortems, regression logs |

**Fixed names (no prefix, must not rename):** `AGENTS.md`

**Fallback rule:** If a file is not in the registry → read prefix → load only if task matches → flag to user that registry needs updating.

---

## Maintenance Rules

**One rule above all: content exists in ONE file only. No duplication.**
**Compact, not incomplete: remove empty sections, never remove rules, edge cases, or reference rows.**

### Adding a new doc
1. Pick prefix from naming convention table.
2. Register in the Registry table above (mandatory).

### Moving content
1. Copy to destination → verify complete → delete from source → update any references.

### Editing existing files
- `AGENTS.md`: session-critical rules and metadata only.
- `GUIDE_*`: coding standards + basic UI. No deep visual rules.
- `STANDARDS_*`: visual/interaction only. No coding standards.
- Registry table: update immediately when any file is added, renamed, or removed.

---

*v1.2.2 — 2026-12-19*
