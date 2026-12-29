<div align="center">

# 忆桥 · Yiqiao

**让 Codex 和 Google Antigravity 在新对话里记得同一个项目。**

[![Windows x64](https://img.shields.io/badge/Windows-x64-176B87)](#快速开始)
[![Release](https://img.shields.io/github/v/release/Layoomiety-why/codex-agy-bridge?label=Release&color=107368)](https://github.com/Layoomiety-why/codex-agy-bridge/releases/latest)
[![License](https://img.shields.io/badge/License-Apache--2.0-425B76)](LICENSE)

[**下载 Windows 版**](https://github.com/Layoomiety-why/codex-agy-bridge/releases/latest/download/Yiqiao.exe)　·　[快速开始](#快速开始)　·　[数据与权限](docs/data.md)　·　[更新记录](https://github.com/Layoomiety-why/codex-agy-bridge/releases)

</div>

上午在 Codex 里决定改用五折交叉验证，下午在 Antigravity 里敲定图表配色。等记忆整合后，在任一端新开对话就可以问：

> 上次为什么改成五折？图表最后选了哪套颜色？

忆桥让两端共用 Codex 整理的长期记忆。摘要不够时，模型可以按索引找到相关对话，回查当时的原话。

<p align="center">
  <img src="docs/images/yiqiao.png" width="740" alt="忆桥 v0.5.0 控制面板，展示两个方向的开关、对话提炼进度和下一次整合的冷却时间">
  <br>
  <sub>v0.5.0 界面预览 · 使用虚构数据演示，首次启动时所有共享选项均关闭</sub>
</p>

## 快速开始

1. **准备环境。** 在同一台 Windows x64 电脑上安装 Antigravity 和 Codex，使用 ChatGPT 账号登录 Codex CLI，确认已启用 v1 本地记忆。当前版本需要 .NET Framework 4.8，验证过的 CLI 版本为 `0.180.0-alpha.5.1`。
2. **下载并运行。** 从 [GitHub Releases](https://github.com/Layoomiety-why/codex-agy-bridge/releases/latest) 下载未签名的 `Yiqiao.exe`，放在固定目录后打开。启动钩子会引用这个路径。
3. **按需开启共享。** 两个方向可以独立使用。只希望 Antigravity 了解已有的 Codex 记忆时，打开第一项即可。
4. **新建对话。** 在任一端新建对话后，可回到忆桥点击「刷新状态」查看最近触发时间。想主动检查一次，点击「立即检查」。关闭窗口后启动钩子仍然生效。

| 开关 | 开启后会发生什么 |
| --- | --- |
| **Codex → Antigravity** | Antigravity 桌面端和 CLI 的新对话接收全局摘要和检索规则。已有对话不回填。 |
| **Antigravity → Codex** | 任一端新建对话时，检查采集开启期间的 Antigravity 消息，提炼后交给 Codex 整合。 |
| **导入全部历史对话** | 额外处理可访问的历史消息，包括采集开启前及暂停期间的消息。首次导入可能消耗较多额度。 |

> [!IMPORTANT]
> **共享范围覆盖所有项目。** 全局摘要可能包含其他项目和个人偏好。提炼会把清洗后的消息及路径发送给在线模型，敏感信息可能漏检。提炼、辅助消息和原生整合都会消耗订阅额度。开启采集还会注册并信任本机忆桥的 Codex 启动命令。请先了解[数据与权限](docs/data.md)。

## 记忆什么时候更新？

| 环节 | 何时执行 |
| --- | --- |
| **检查** | 在任一端新建对话，或点击「立即检查」。无需常驻进程或计划任务。 |
| **提炼** | 单条对话闲置满 6 小时后，每轮最多处理 4 条。消息更新后重新计时。 |
| **整合** | 有待整合素材，且距上次成功整合结束已满 6 小时，忆桥才会尝试唤起 Codex。 |

两个计时互相独立。比如上午 10 点整合完成，下午 2 点又提炼出新素材，忆桥会保留素材，**16 点前不会为此创建辅助对话**。16 点后，等任一端下次触发再判断。只使用 Antigravity 也能触发这次检查。

<details>
<summary><strong>为什么已经提交了素材，新对话还没想起来？</strong></summary>

提交、整合和收录是不同的步骤。Codex 会筛选值得长期保留的内容。面板可以显示检查结果、摘要和索引更新时间，无法确认某条内容一定被收录或被模型读取。当前只支持沿已有索引回查原文。

忆桥通过已登录的本机 CLI 使用 GPT-6 Luna（Low）提炼。额度未知或可用窗口剩余不足 25% 时暂停。符合条件时，忆桥会通过一条简短的辅助消息唤起原生整合，完成后核验并删除辅助对话。详见[提炼与整合机制](docs/phase-one.md)。

</details>

<details>
<summary><strong>怎么暂停、升级或卸载？</strong></summary>

关掉对应开关即可暂停，已提交的资料和进度会保留。升级时关闭旧版，在原路径替换 EXE。卸载前先点击「恢复原始配置」，确认移除忆桥的钩子、设置和可确认归属的扩展资料，再删除程序。原始对话和已整合的记忆会保留。详见[数据与卸载说明](docs/data.md)。

</details>

## 开发与验证

在 Windows x64 上使用 PowerShell 和 .NET Framework 4.8 构建。运行测试还需要 Python 3，本地回环测试需要已安装 Codex CLI。

```powershell
./build.ps1
./build.ps1 -Fixture
python -X utf8 tests/smoke.py
python -X utf8 tests/consolidation.py
python -X utf8 tests/cli_loopback.py
```

发布程序生成在 `dist/Yiqiao.exe`。测试使用虚构数据与隔离目录。提交问题时，请隐去对话正文、账号标识、个人路径和登录信息。

[工作原理与实验](docs/design-and-validation.md) · [产品需求与验收](docs/requirements.md) · [提炼与整合测试](docs/phase-one.md)

## 许可证

忆桥采用 [Apache License 2.0](LICENSE)。内置的记忆提炼模板源自 [OpenAI Codex](https://github.com/openai/codex/tree/cfbdbdcc4a6308425c91e70d30fca332f1bdd530/codex-rs/memories/write/templates/memories)，保留[上游许可证](src/upstream/LICENSE)和[声明](src/upstream/NOTICE)。

本项目由社区独立开发，与 OpenAI、Google 无官方隶属关系。
