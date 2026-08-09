# ccswitch-codex-session-repair
用于修复通过 CCSwitch 将 Codex 模型按 ChatGPT → DeepSeek → ChatGPT 切换后出现的会话无法继续问题，提供简单的 Windows GUI。

目前处理的错误特征包括：

- `reasoning.content` 格式不兼容
- `Expected an ID that begins with 'ws_'`
- 对话内容过多后，自动压缩失败或上下文空间不足

程序会根据会话 ID 查找对应的 JSONL 会话文件，并在修改前自动创建备份。

## 使用前注意

1. 修复前请完全退出 Codex。
2. 程序会自动创建原始会话文件的备份。
3. 本工具是个人制作的非官方工具，且没有大量测试验证稳定可用
