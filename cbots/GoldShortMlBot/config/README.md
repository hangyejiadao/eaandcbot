# GoldShortMlBot 配置目录

本目录只保留无敏感值的示例文件。

真实 Client ID、Client Secret、access token 和 refresh token 必须通过以下方式之一提供：

1. 运行 `Research/scripts/fetch_ctrader_data.py set-credentials`，写入 Windows 凭据管理器。
2. 通过进程级环境变量注入，变量名见 `credentials.example.env`。

禁止把真实值写入 `credentials.example.env`、提交到 Git、粘贴到构建日志或回测脚本。
