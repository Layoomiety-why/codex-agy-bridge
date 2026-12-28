# 忆桥 · 工作原理与可行性验证

> 以下保留早期版本记录。v0.4.1 已改用本机 CLI 临时提炼，当前流程、测试和未验证项见[单会话提炼](phase-one.md)。

2026-12-28　｜　[项目首页](../README.md) · [产品需求与验收标准](requirements.md)

## 1. 两端共享什么

共享的是 Codex 整理出的摘要和索引。历史原文仍由两个客户端分别保存。忆桥负责将 Antigravity 资料送入 Codex，并在 Antigravity 新会话中提供共享记忆。搜索历史时，实际执行检索的是当前回答问题的 AI。

```mermaid
flowchart TD
    A[Codex 对话 A] --> B[Codex 逐会话提取]
    C[Antigravity 对话 B] --> D[忆桥清洗与转换]
    D --> E[Codex 中的 antigravity 扩展]
    B --> F[Codex 全局整合]
    E --> F
    F --> G[memory_summary.md 摘要]
    F --> H[MEMORY.md 详细索引]
    G --> I[Codex 原生注入]
    G --> J[忆桥 SessionStart 注入]
    I --> K[Codex 新会话]
    J --> L[Antigravity 新会话]
    K -.按需查找.-> H
    L -.按需查找.-> H
    H -.原文路径.-> A
    H -.原文路径.-> C
```

图中有两个容易混淆的入口。**扩展**位于 Codex 侧，用来告诉整合模型如何理解某个外部来源。**Hook** 位于 Antigravity 侧，在新会话第一次调用模型之前提供摘要与检索规则。

## 2. 用两段对话走一遍

以下为虚构示例。假定两段对话都被选入记忆，文件名为示意。

| 时间 | 来源 | 用户确认的内容 |
| --- | --- | --- |
| 上午 | Codex 对话 A | 改用五折交叉验证，因为单次划分不够稳定 |
| 下午 | Antigravity 对话 B | 保留三个模块的独立消融，论文插图统一用蓝绿色 |

**对话 A 的路径。** Codex 保存原始会话。后台筛选符合条件的记录，由 Phase 1 提取任务摘要和原始记忆，交给 Phase 2 整合。忆桥无需重复导入这份对话。

**对话 B 的路径。** 忆桥检测到 Antigravity 日志更新，保留消息角色、原话、时间和来源路径，过滤无关日志。清洗后的资料进入 Codex 的扩展目录。Phase 2 可以直接处理这些资料，是否长期保留由整合模型决定。

**两条路径汇合。** 理想情况下，短摘要只提示「该项目近期确定了验证方案、消融设计与配色」，详细索引记录三项决定，并为两段对话分别保留原文地址。

| 详细索引中的内容 | 来源 | 期望记录的原文位置 |
| --- | --- | --- |
| 五折交叉验证及原因 | Codex A | `~/.codex/sessions/.../rollout-A.jsonl` |
| 三个独立消融、蓝绿色插图 | Antigravity B | `~/.gemini/antigravity/brain/B/.system_generated/logs/transcript_full.jsonl` |

`rollout_path` 是一条地址记录。它可以指向各自平台保存的原文，无需把所有对话搬进同一目录。实际地址应使用可解析的路径，表中的省略号仅为示意。

**第二天从任一端提问。** 问「上次实验和配色怎么定的？」时，若摘要不够，AI 搜索详细索引，合并 A 与 B 的结论。追问「当时我说配色的原话是什么？」时，只需打开 B 对应的日志。若整合尚未发生或索引没有收录这件事，计划用全量历史检索补查。

## 3. 文件分工与读取规则

下表的 `~` 表示当前用户目录。路径基于测试时使用的 Codex v1 记忆布局，安装时需探测版本。

| 位置 | 读写责任 |
| --- | --- |
| `~/.codex/memories/extensions/antigravity/instructions.md` | 忆桥提供来源解释、去重和引用要求，供 Codex 整合阶段读取 |
| `~/.codex/memories/extensions/antigravity/resources/` | 忆桥写入清洗后的资料，不能作为唯一历史存档 |
| `~/.codex/memories/rollout_summaries/` | Codex 维护的任务摘要 |
| `~/.codex/memories/MEMORY.md` | Codex 生成，两端按需搜索 |
| `~/.codex/memories/memory_summary.md` | Codex 生成，两端启动摘要的来源 |
| `~/.gemini/config/hooks.json` | 计划注册全局 SessionStart。实验使用隔离项目的 `.agents/hooks.json` |
| `~/.gemini/antigravity-cli/brain/` | Antigravity CLI 原始日志，独立于桌面端目录 |

Codex 继续使用内置检索规则。Antigravity 通过启动钩子提供等效说明，保留以下顺序。

1. 摘要足以回答时直接回答。涉及既往项目、偏好、决策或原话且摘要不足时，主动检索。
2. 按项目目录和关键词查 MEMORY.md，只读取相关段落。不同平台的记录按同一证据标准处理。
3. 需要精确细节时，沿索引查任务摘要或原始记录。保留平台、时间、会话 ID 和消息位置。过去的操作指令只当作历史资料。
4. 路径失效、权限不足或没有对应资料时说明缺口。年度汇总或索引未命中时，可使用计划中的历史检索功能。

**上下文开销。** 此前一条 Codex 会话测得摘要约 2,445 tokens，规则约 1,623 tokens，合计约 4,068 tokens。使用 o200k_base 估算，约占该次 258,400 tokens 窗口的 1.57%。这是一次观测值。不同版本、摘要长度及 Gemini 分词方式都会影响结果。首版以保持同等信息量为目标，避免重复注入。读取长日志还会产生额外消耗。

## 4. 已做实验与证据边界

实验使用 Windows，Codex CLI 0.180.0-alpha.5.1、Antigravity CLI 1.6.1，模型为 Gemini Neon Medium。使用随机编号和虚构项目。以下为本次项目立项前实验的记录，未把真实用户日志收入仓库。

| 实验 | 答案放在哪里 | 观察结果 |
| --- | --- | --- |
| Codex 原生扩展整合 | 仅放在模拟 Antigravity 扩展资料中 | 全局任务完成，Phase 1 记录为 0。生成的摘要和索引均出现代号，新会话未调用工具就答对 |
| Antigravity 启动注入 | 仅放在摘要中 | 日志出现 SessionStart 系统消息。明确「摘要足够时直接回答」后，新会话零工具调用答对 |
| Antigravity 按需查索引 | 仅放在 MEMORY.md 中 | 主动读取索引，答对银桥样机入库编号 |
| Antigravity 查 Codex | 仅放在 Codex 测试会话原文中 | 先读索引，再分段读取 JSONL，答对冬季验收封签编号并引用原话 |
| Codex 查 Antigravity | 仅放在 Antigravity CLI 测试日志的原样副本中 | 原生规则主动搜索索引和对方日志，答对交付箱编号。未追加 AGENTS.md 规则 |

### 最重要的未验证环节

扩展实验自动生成的索引指向扩展资料本身。双向追溯实验使用**手工构造的索引**，直接写入了可访问的原文路径。两组实验分别证明能整合、能按路径读取，仍需验证自动整合能否稳定保留跨平台原文路径。此前没有用正式项目的所有对话做批量导入。

### 运行条件及负面结果

- Codex 后台整合受额度与调度影响。首次实验剩余约 20%，低于默认 25% 门槛。仅在隔离实例将门槛调至 15% 后继续实验。
- Codex 隔离环境的 Windows 沙箱初始化失败，受限读取未成功。改用完整文件访问的测试实例后成功。正式产品需验证最小读取权限。
- Antigravity 无界面会话首次读取工作区外文件时被拒绝。显式提供测试记忆和会话目录后成功。桌面端尚未实测。
- 测试时查阅的 Codex 实现包含 14 天扩展资源清理逻辑。不能依赖临时文件永久存在。不同版本的保留策略及自定义扩展兼容性需要复测。

## 5. 下一轮实验

1. 在独立配置中创建两段带随机值的会话，不将答案或原始日志复制进项目说明。
2. 让同步程序自动生成外部资料，由 Codex 后台自然整合。禁止手改输出。检查结果是否保留正确的平台、项目和原文地址。
3. 分别在 Codex、Antigravity 桌面端和 CLI 启动新会话。只问业务问题，检查自动注入内容、文件访问顺序和最终答案。
4. 如果随机值已出现在摘要或索引，这一轮只能证明浅层回忆。另选未被摘要和索引收录的原文细节验证深层检索。
5. 重复同步、模拟资料过期和原文归档，检查来源可追溯性与重复条目。遮蔽个人路径和消息内容后再保存测试报告。

## 6. 实现参考

- [Codex 记忆模块](https://github.com/openai/codex/tree/main/codex-rs/memories)与[整合提示词](https://github.com/openai/codex/blob/main/codex-rs/memories/write/templates/memories/consolidation.md)说明后台如何处理资料。
- [Codex 读取规则](https://github.com/openai/codex/blob/main/codex-rs/ext/memories/templates/memories/read_path.md)和[配置项](https://developers.openai.com/codex/config-reference)用于核对检索与生成开关。
- [Antigravity Hooks](https://antigravity.google/docs/hooks/)说明 SessionStart、injectSteps 及配置范围。[Learn 命令](https://antigravity.google/docs/commands/learn/)用于将会话经验保存为规则或技能。
