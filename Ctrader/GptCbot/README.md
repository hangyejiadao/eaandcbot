# GptCbot

这是一个 cTrader cBot 示例项目，会在每根 K 线收盘后把最近行情摘要发送给 OpenAI，再按模型返回的 JSON 决策执行 `buy`、`sell`、`hold` 或 `close_all`。

## 使用方法

1. 打开 `GptCbot.sln`。
2. 在 cTrader 参数里填写 `OpenAI API Key`，或者在系统环境变量里设置 `OPENAI_API_KEY`。
3. 先在模拟盘运行，默认 `Allow Order Execution = false`，只打印 AI 决策不下单。
4. 确认日志和返回结果正常后，再把 `Allow Order Execution` 改成 `true`。

## 说明

- 默认模型是 `gpt-4o-mini`，你也可以改成自己账号可用的模型。
- 机器人使用 OpenAI `Responses API`，并要求模型按 JSON Schema 返回结构化交易决策。
- 这是基础示例，不适合直接上实盘。建议先增加你自己的风控、过滤器和回测逻辑。
