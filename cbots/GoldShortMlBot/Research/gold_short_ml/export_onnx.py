"""把 LightGBM 导出为 cBot 可直接读取的 ONNX 概率张量。"""
from __future__ import annotations

from pathlib import Path
import numpy as np
from onnxmltools.convert import convert_lightgbm
from onnxmltools.convert.common.data_types import FloatTensorType

from . import config as cfg


def _rename_tensor(graph, old_name: str, new_name: str) -> None:
    """同步重命名 ONNX 节点输出和图输出引用。

    Args:
        graph: ONNX GraphProto。
        old_name: 转换器产生的旧张量名。
        new_name: 冻结合同名 probabilities。

    Returns:
        None；原地修改 graph。
    """
    for node in graph.node:
        for index, name in enumerate(node.output):
            if name == old_name:
                node.output[index] = new_name
    for output in graph.output:
        if output.name == old_name:
            output.name = new_name


def _strip_zipmap(graph) -> None:
    """删除 ZipMap 字典输出，保留 float32 [N,2] 概率张量。

    Args:
        graph: ONNX GraphProto。

    Returns:
        None；不存在 ZipMap 时保持原图。
    """
    from onnx import TensorProto, helper
    zipmap = next((node for node in graph.node if node.op_type == "ZipMap"), None)
    if zipmap is None:
        return
    probability_input = zipmap.input[0]
    graph.node.remove(zipmap)
    keep = [output for output in graph.output if output.name not in set(zipmap.output) and output.name != "label"]
    del graph.output[:]
    graph.output.extend(keep)
    _rename_tensor(graph, probability_input, cfg.ONNX_OUTPUT_NAME)
    graph.output.append(helper.make_tensor_value_info(cfg.ONNX_OUTPUT_NAME, TensorProto.FLOAT, [None, 2]))


def export_model(model, path: str | Path) -> None:
    """导出固定 input/probabilities 节点名的 ONNX 模型。

    Args:
        model: 已训练 LGBMClassifier。
        path: model.onnx 输出路径。

    Returns:
        None。
    """
    import onnx
    initial_types = [(cfg.ONNX_INPUT_NAME, FloatTensorType([None, cfg.N_FEATURES]))]
    graph = convert_lightgbm(model, initial_types=initial_types)
    _strip_zipmap(graph.graph)
    onnx.save(graph, str(path))


def verify_onnx(model, path: str | Path, x: np.ndarray, tolerance: float = 1e-6) -> dict:
    """比对 LightGBM 与 ONNX Runtime 上涨概率。

    Args:
        model: 训练端模型。
        path: ONNX 文件路径。
        x: 已标准化黄金样本。
        tolerance: 最大允许绝对误差。

    Returns:
        节点、形状、误差和是否通过门禁。

    Raises:
        RuntimeError: 误差超过 tolerance 或节点合同不符。
    """
    import onnxruntime as ort
    sample = x[: min(256, len(x))].astype(np.float32)
    session = ort.InferenceSession(str(path), providers=["CPUExecutionProvider"])
    input_name = session.get_inputs()[0].name
    outputs = [item.name for item in session.get_outputs()]
    got = session.run([cfg.ONNX_OUTPUT_NAME], {input_name: sample})[0]
    expected = model.predict_proba(sample)[:, 1]
    difference = float(np.max(np.abs(got[:, 1] - expected)))
    result = {
        "input": input_name,
        "outputs": outputs,
        "shape": list(got.shape),
        "max_abs_diff": difference,
        "passed": bool(input_name == cfg.ONNX_INPUT_NAME and cfg.ONNX_OUTPUT_NAME in outputs and difference < tolerance),
    }
    if not result["passed"]:
        raise RuntimeError(f"ONNX 一致性门禁失败: {result}")
    return result
