# GUIDE_developer — Implementation rules for VR_MultiplayDemo

---

## Rules

> Hard constraints. AI must follow unconditionally. Add project-specific rules here.

| Rule | Detail |
|------|--------|
| No unsolicited refactor | Never refactor working code unless explicitly asked |
| Git operations | No push or commit without explicit user approval |
| TDD | Write or update tests before implementation for anything affecting data, routing, rendering, or business logic |
| Unity 资产安全与禁止修改示例目录 | 严禁直接手改 `.unity`、`.prefab`、`.asset`、`.meta` 底层 YAML；禁止擅自修改 `Assets/Samples/` 与 `Assets/UnityTechnologies/` 目录 |
| 改后重编与控制台校验 | 修改或新增 C# 脚本后，如 Unity Editor 运行中，执行 `unity command script recompile` 与 `unity command console status` 确认无报错 |
| 跨模块隔离原则 | 不得在 `Assets/VRMPAssets/`（`VRMP` 程序集）中直接引用或硬编码 `Team_*` 业务模块；`Team_*` 之间亦禁止直接耦合 |
| 禁止复制底座网络组件 | 需要网络拉杆、滑块、抓取物时，必须复用或继承 `VRMPAssets` 中的 `NetworkBaseInteractable`、`NetworkXRLever`、`NetworkedSlider` 等，禁止跨文件夹复制源码 |
| 编辑器代码隔离 | `CustomEditor`、`PropertyDrawer` 与编辑器菜单脚本必须放置在 `Editor/` 目录或独立 Editor `.asmdef` 内，不得混入运行时脚本文件 |
| 统一文件编码 | 所有 `.cs` 脚本必须使用 UTF-8 编码保存，防止日文/中文注释出现 Shift-JIS 乱码 |

---

## Refactoring Standards

| Rule | Detail |
|------|--------|
| No unsolicited refactor | Never refactor working code unless explicitly asked — even if it violates standards above |

### When to Extract a Function

| Trigger | Action |
|---------|--------|
| Logic or template appears **2+ times** | Extract immediately — no exceptions |
| Function body exceeds **20 lines** | Extract inner logic into named helpers |
| Inline expression requires a comment to understand | Extract into a named function instead |
| Template string contains repeated HTML structure | Extract into a builder function |

### When to Split a File

| Trigger | Action |
|---------|--------|
| File exceeds **200 lines** | Review — split if multiple responsibilities |
| File exceeds **400 lines** | Split mandatory — one responsibility per file |
| File contains 2+ unrelated concept groups | Split regardless of line count |
| A function is reused across 2+ files | Move to a shared helper file |

### Module Structure Rules

| Rule | Detail |
|---------|--------|
| One responsibility per file | A file does one thing: builds one section, processes one data type, or holds one group of helpers |
| Orchestrators stay thin | Entry-point files contain only: data calls, cache logic, output rendering, event binding |
| Helpers are stateless | Helper functions must be pure — no side effects, no global reads |
| Shared helpers live in one place | If 2+ files need the same helper, extract to a shared `*-helpers` file — never duplicated |
| Import direction is one-way | Helpers never import from orchestrators. Processors never import from renderers |

### Zero-Loss Refactor Protocol

Use for any file split, large refactor, or move:

1. **Audit** first
2. **Create targets** before removing old code
3. **Bridge** with re-exports or adapters
4. **Verify** with typecheck and tests
5. **Cut** only after behavior is stable
6. **Verify again** after cleanup

Do not skip the bridge phase for large moves. It is the main guardrail against broken imports and partial refactors.

Other docs should name this protocol, not duplicate its full steps.

### Anti-Patterns (Banned)

| Pattern | Why it fails | Fix |
|---------|-------------|-----|
| Logic duplicated across files | Conflicts when one is updated | Extract to shared helper |
| One file doing data + rendering + events | Violates SRP, hard to cache | Split into processor / renderer / controller |
| Importing a full module for one constant | Unnecessary coupling | Move constant to shared constants file |
| 在 `Update()` 中重复 `AddListener` 或 `GameObject.Find` | 引发严重内存泄漏/事件雪崩（如 `TwinObjectPrimary.Update`）及脆弱名字耦合 | 在 `Awake`/`OnEnable` 中配对订阅与解绑；使用序列化引用或注册表 |
| 遍历并暴力禁用物体上全部 `MonoBehaviour` | 会误杀同物体的 `XRGrabInteractable`、`NetworkBehaviour` 等核心组件（如 `Team_Medical` `DisableMovers`） | 精确禁用目标控制组件或使用状态标志位 |
| 跨场景使用不清理的 `DontDestroyOnLoad` 业务单例 | 从 `Lobby` 反复进出子场景导致状态残留和引用丢失（如 `Team_Defence` `GameManager`） | 仅由底座管理跨场景持久化，子场景业务管理器随场景生命周期创建销毁 |
| 在共享 `ScriptableObject` 资产中存放可变运行时字段或反向调用状态机切换 | 多实体共享同一 SO 时发生状态/协程互相覆盖，且破坏状态裁决边界 | SO 仅保存只读配置，运行时字段注入独立 Context 对象；状态转换统一收口至 `IState` |
| 声明只写不读的 `NetworkVariable` | 新加入/断线重连客户端无法同步中途状态（如 `AssemblyParts`） | 为 `NetworkVariable` 绑定 `OnValueChanged` 并在 `OnNetworkSpawn` 同步初始值 |

---

## Architectural Defaults

### State & Storage Registry
If the system maintains state (e.g., Cache, Environment Variables, Database Tables, LocalStorage, Memory pools), it must be explicitly registered in an `ARCH_` document.
- **Rule**: No ad-hoc or undocumented keys/variables. All global state identifiers must be centralized to prevent collision and ensure predictable cache invalidation.
- **Project Application**: 联机连接状态（`ConnectionState`）、场景枚举（`NetworkSceneManager.SceneListEnum`）、玩家网络变量（`XRINetworkPlayer`）、及各团队静态注册表（如 `SpotEffectController._spotControllers`）登记于 [ARCH_technical-specs.md](ARCH_technical-specs.md) 与对应 `LOGIC_*.md`。

### Namespace & Collision Governance
Define strict naming boundaries for shared resources to prevent collision.
- **Resource Namespaces**: Use prefixes for global resources (e.g., API routes `/api/v1/`, Env vars `APP_DB_*`, UI tokens `.ui-`).
- **Priority Layering**: If resources stack or conflict (e.g., execution order, system ports, visual Z-indexes), define an absolute hierarchy in the documentation.
- **Project Application**: 目标程序集与命名空间规范如下：`VRMPAssets` 使用 `XRMultiplayer`；`Team_Construction` 使用 `PXR.Construction.*`；`Team_Manufacturing` 使用 `Manufacturing`；`Team_Defence`、`Team_Medical`、`Team_Prevention` 后续应补齐 `.asmdef` 与独立命名空间，避免全局类名冲突（如 `GameManager` 与 `ColliderType` 重名风险）。

---

## Reference

Reference tables: [REF_developer-reference.md](./REF_developer-reference.md).

---

## Edge Cases

- **XRI 事件回环防护**：通过网络 RPC 更新本地 `XRLever` / `XRKnob` / `Slider` 时，赋值前必须先移除监听再重新绑定，避免再次触发 `SendTo.Owner` 回环（参考 `NetworkXRLever.cs`）。
- **URP VR Single-Pass Instanced 描边**：自定义 `ScriptableRenderPass` 设置渲染目标与投影矩阵时必须留意 `depthSlice = -1` 与 RenderGraph 兼容路径（参考 `Team_Defence/Scripts/OutlineEffect/OutlineRenderPass.cs`）。

---

*v1.2.2 — 2026-12-12*
