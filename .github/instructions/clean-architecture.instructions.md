---
applyTo: "**"
description: Clean architecture, layered boundaries, headless-first design, pragmatic engineering principles, and GUI responsiveness guardrails.
---

# Clean Architecture & Engineering Standards

1. **Layered Boundaries & No Reverse/Circular Dependencies:**
   - Maintain strict separation of responsibilities across layers (`native/TrueHDRCore/`, `src/TrueHDR.Core/`, `src/TrueHDRPhotoConverter/`).
   - Lower layers (`TrueHDRCore`, `TrueHDR.Core` models, services, and CLI) must **never reference WinUI 3 / presentation modules**.
   - Place shared data contracts and configuration types in neutral, dependency-free modules to prevent circular dependencies.
2. **Headless-First Design:**
   - All business logic, metadata inspection, renaming, codec orchestration, and CLI workflows must be executable and testable in headless mode (`xUnit` / `--cli`) without initializing a WinUI 3 GUI runtime.
3. **Core Architectural Separations:**
   - **Separation of Concerns (SoC):** Keep distinct domains in focused, autonomous modules; avoid monolithic god-files.
   - **Mechanism vs. Policy:** Separate low-level execution mechanisms (native C++23 encoders, IPC worker process, Win32 COM dialogs, file I/O) from high-level orchestration and domain policy.
   - **Command-Query Separation (CQS):** Methods either mutate state (Command) or return data without side effects (Query) — never hide state mutations inside read queries.
   - **Interface vs. Implementation:** Communicate across boundaries through clear abstractions (`ICodecEngine`, `IAbortableCodecEngine`) so implementations stay testable and replaceable.
4. **Pragmatic Engineering (SOLID, KISS, DRY, YAGNI, Fail-Fast):**
   - Apply **SOLID** pragmatically alongside **KISS**, **DRY**, and **YAGNI** — prefer simple, readable, modular designs over speculative abstractions or over-engineering.
   - **Fail-Fast:** Detect invalid inputs, broken invariants, and unexpected states immediately at the boundary and surface explicit errors instead of continuing silently.
5. **GUI Responsiveness & Modularity:**
   - **Never block the WinUI 3 UI thread:** Offload network requests, disk/image work, and native encoding to background tasks / out-of-process worker hosts (`Task.Run`, `OutOfProcessCodecEngine`).
   - Split views, dialogs, and Win32/localization helpers into focused modules (`Views/`, `Services/`) rather than monolithic window files.
   - For large lists or tables, prefer virtualized WinUI controls (`ListView` / `ItemsRepeater`) over heavy manually populated element trees.
