"""BreakoutOnnxBot 离线训练管线（Python 实现）。

本包实现 `BreakoutOnnxBot/AI突破EA cBot机器学习策略设计文档.md` §6-§9 的 v1 冻结契约：
数据审计 -> 特征计算 -> 突破事件与标注 -> 时序数据集 -> LightGBM 训练 -> ONNX 导出。

模块职责：
    config:      冻结契约（特征顺序、阈值、标签规则、切分比例、ONNX 节点名）。
    data:        OHLC 加载、质量审计、合成行情生成。
    features:    逐根滚动特征计算（仅用已收盘数据）。
    labels:      突破事件识别与真假突破标注。
    dataset:     数据集构建、严格时序切分、泄漏审计。
    train:       LightGBM 训练、评估、scaler.json 导出。
    export_onnx: ONNX 导出（固定节点名）与推理一致性验证。
    report:      Markdown 运行报告生成。
"""
