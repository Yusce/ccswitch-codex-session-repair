# ccswitch-codex-session-repair
用于修复通过 CCSwitch 将 Codex 模型按 ChatGPT → DeepSeek → ChatGPT 切换后出现的会话无法继续问题，提供简单的 Windows GUI。

目前处理的错误特征包括：

- `reasoning.content` 格式不兼容

例如
`[ArrayParam] [input[7].content] [array_above_max_length] Invalid 'input[7].content': array too long. Expected an arraywith maximum length 0, but got an array with length 1 instead.`

- `Expected an ID that begins with 'ws_'`

例如
`[ApildParam] [input[973].id] [invalid_id_prefix] Invalid 'input[973].id': 'call_00_29LIsoSybPelkhQcZbfG2255'. Expected anID that begins with 'ws'.`

- 对话内容过多后，自动压缩失败或上下文空间不足

例如
`Error running remote compact task: Codex ran out of room in the model's context window. Start a new thread or clearearlier history before retrying.`

程序会根据会话 ID 查找对应的 JSONL 会话文件，并在修改前自动创建备份。

## 使用前注意

1. 修复前请完全退出 Codex。
2. 程序会自动创建原始会话文件的备份。
3. 本工具是个人制作的非官方工具，且没有大量测试验证稳定可用
