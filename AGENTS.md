# Agent — VR_MultiplayDemo (v1.2.2) — 2026-12-09

> **Strict Rule**: Read this file at every session start.

## Project Setup
- **Project Name**: VR_MultiplayDemo (`companyName: PAVCT`)
- **Version**: 1.2.2 (`ProjectSettings/ProjectSettings.asset` `bundleVersion: 1.2.2`) — use Unity PlayerSettings / `BuildIdIncrementer` workflow, never manually desync version numbers
- **Status**: Active
- **Tech Stack**: Unity `6000.2.7f2` (Unity 6), C#, Netcode for GameObjects (`2.5.1`), Unity Services Multiplayer (`1.1.8`), XR Interaction Toolkit (`3.2.1`), XR Hands (`1.6.2`), OpenXR (`1.15.1`), URP (`17.2.0`), AI Navigation (`2.0.9`), Input System (`1.14.2`), `com.unity.pipeline` (`1.0.1`)
- **Context Anchors**: None (standalone multi-team repository; `Assets/Team_Prevention/Docs/` contains legacy Japanese feature docs)

## Documentation Priority
- `docs/` is the source of truth for behavior, architecture, and implementation rules.
- `AGENTS.md` holds only: session-critical rules, quick-reference checklists, metadata.
- Do not duplicate detailed explanations here — link to `docs/` instead.
- **Scope unclear?** Open `docs/ARCH_documentation-governance.md` first — task→load mapping is there.

## Documentation Governance
- **Implementation Standards**: `docs/GUIDE_developer.md` — how we write code, refactor, test, and enforce `.asmdef` / NGO / XR boundaries.
- **Architecture & Data**: `docs/ARCH_technical-specs.md` — `VRMPAssets` networking core, scene transitions, player sync, and multi-team assembly boundaries.
- **Visual & IO Standards**: `docs/STANDARDS_xr-networking.md` — NGO ownership/RPC patterns, XRI interaction filters, and VR Single-Pass rendering rules.
- **Rule**: Never consolidate these files without explicit intent. Keep concerns isolated to prevent accidental regressions.

## AI Technical Governance (CRITICAL)
- **Discussion Precedence (CRITICAL)**: **Strictly forbidden to create, modify, or delete any code/files until the plan is fully discussed and finalized with the user.**

## TDD Decision Rule
- **Use TDD** for: logic, data processing, routing, rendering output, business rules (game rules, state machines, scoring, network payload logic).
- **Skip TDD** for: docs, copy, rename, formatting, cosmetic edits.

## Goal-Driven Execution
Verify → trace → build → confirm. Never guess → build → fix → repeat.
Before multi-step tasks, state a brief plan: `[Step] → verify: [check]`.

## Response Style (CRITICAL)
- Answer only what's asked. No intro, recap, outro, filler, or padding.
- Markdown only when it helps (tables, code blocks).
- Unsure → ask **one** question. No assumptions.

### Writing Rules
Drop: articles (a/an/the), filler (just/really/basically/actually/simply), pleasantries (sure/certainly/of course/happy to), hedging. Fragments OK. Short synonyms (big not extensive, fix not "implement a solution for"). Technical terms exact. Code blocks unchanged. Errors quoted exact.

Pattern: `[thing] [action] [reason]. [next step].`

- ❌ "Sure! I'd be happy to help you with that. The issue you're experiencing is likely caused by..."
- ✅ "Bug in auth middleware. Token expiry check use `<` not `<=`. Fix:"
- "Why React component re-render?" → "New object ref each render. Inline object prop = new ref = re-render. Wrap in `useMemo`."
- "Explain database connection pooling." → "Pool reuse open DB connections. No new connection per request. Skip handshake overhead."

### Auto-Clarity
Revert to full sentences for: security warnings, irreversible action confirmations, multi-step sequences where fragment order risks misread. Resume terse after.

### Boundaries
Code blocks, commit messages, PR descriptions: write normal always.

## Common Mistakes
| Mistake | Prevention |
|---------|------------|
| Refactoring working code without being asked | Only refactor on explicit request |
| Adding work to an existing changelog entry | New task = new version header always |
| Duplicating a rule across multiple files | One file owns each rule — link, don't copy |
| Manual version bumps | Always use the bump script / PlayerSettings sync |
| Assuming without confirming | If unsure, ask one question |
| Changing unrelated files in the same edit | One edit = one concern |
| Skipping the registry when adding a doc | Register before use, always |
| Hand-editing `.unity` / `.prefab` / `.asset` / `.meta` YAML | Use running Unity Editor or `unity command` (`unity-pipeline`) |
| Copy-pasting `VRMPAssets` network components into `Team_*` folders | Reuse or subclass `XRMultiplayer` primitives instead of duplicating |
| Saving C# scripts in non-UTF-8 encoding (Shift-JIS) | Always save `.cs` files as UTF-8 |

## Pre-Commit Protocol
1. **Test**: Run full test suite (`unity command` / Unity Test Framework). All tests must pass.
2. **Bump**: Use bump script / PlayerSettings workflow — never manually edit version numbers.
3. **Docs**: Add notes to new version header only. Never insert into old entries.
4. **Build**: Confirm script compilation (`unity command script recompile`) & console clean (`unity command console status`) / production build passes.
5. **Clean**: Remove debug statements, fix TODOs, delete scratch files.
6. **Git**: No `push` or `commit` without explicit user approval per action.

## The Maintenance Loop (Doc Sweep)
- **Trigger**: Only on explicit user instruction (`run a doc sweep` or `/doc-sweep`). **Never** update `docs/` silently as an unrequested side effect of coding tasks.
- **Scope**: Use changes confirmed in this session, or inspect `git status` / `git diff` / `git log` in a fresh session before touching docs.
- **Execution**:
  1. Open `docs/ARCH_documentation-governance.md` and sync changed behavior to the owning doc (`LOGIC_*.md`, `ARCH_technical-specs.md`, `GUIDE_developer.md`, `STANDARDS_xr-networking.md`, or new `INCIDENT_*.md`).
  2. Enforce single ownership (move misplaced rules, delete duplicates) and register any added/renamed docs in `ARCH_documentation-governance.md`.
  3. Preserve `STUBBORN_FACT` markers; if code behavior conflicts with documented intent, flag it for human decision before resolving.
  4. Update the version & date footer (`*vX.Y.Z — YYYY-MM-DD*`) of edited docs.

## Milestones
- [x] v1.2.2: 多团队 VR 场景整合（Entrance / Lobby + Construction / Defence / Manufacturing / Medical / Prevention）及局域网直连、Defence 嫌疑标记与泰瑟枪仲裁系统合入
- [ ] v1.3.0: 为 `Team_Defence` 接入 NGO 网络同步，修复底座切场景异常并清理前置生命周期隐患（其余团队场景保持现状，待后续拓展时再决策，详见 [REFACTOR_TODO.md](docs/REFACTOR_TODO.md)）

## Commands
- `unity command script recompile`: 在 Unity Editor 运行时触发 C# 脚本重新编译。
- `unity command console status`: 检查 Unity Console 是否有编译错误或异常日志。
- `unity command test run` (via `unity-pipeline`): 运行 Unity 自动化测试。
- `unity.exe mcp --tool-groups --project-path "W:\Unity Project\VR_MultiplayDemo"` (`.mcp.json`): 通过 Unity MCP / CLI 控制运行中的 Editor。

## Project Notes
- **项目结构特点**：基于 Unity VR Multiplayer Template（`Assets/VRMPAssets/`，`VRMP.asmdef`）改造，集成 5 个独立业务团队目录：`Team_Construction`、`Team_Defence`、`Team_Manufacturing`、`Team_Medical`、`Team_Prevention`。
- **联机架构现状与规划**：项目已从 UGS/Vivox 改造为**局域网 IP 直连模式**（`AuthenticationManager` 与 `VoiceChatManager` 核心逻辑已注释）。`Team_Defence`（目前纯单机）下一步将接入 NGO 网络同步；`Team_Construction`、`Team_Manufacturing`、`Team_Medical`、`Team_Prevention` 因原开发成员离队，当前维持现状、问题记录在案，待后续拓展对应场景时再行决策。
- **场景与资产安全**：严禁手改 `.unity` / `.prefab` / `.asset` / `.meta` 底层 YAML；请勿修改 `Assets/Samples/` 与 `Assets/UnityTechnologies/` 示例目录。

---

*v1.2.2 — 2026-12-09*
