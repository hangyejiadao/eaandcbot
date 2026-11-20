"""ONNX 导出（冻结节点名）与 ORT 推理一致性验证（设计文档 §9）。

模型契约：
    输入节点 `input`：float32，形状 [None, N_FEATURES]（已标准化的特征张量）。
    输出节点 `probabilities`：float32，形状 [None, 2]，第 2 列 = 有效突破概率。

导出用 onnxmltools 的 LightGBM 转换器（skl2onnx 1.20 起不再内置 LightGBM
转换器）；导出后把概率输出张量统一改名为契约要求的 `probabilities`。
"""

from __future__ import annotations

from pathlib import Path

import numpy as np
from onnxmltools.convert import convert_lightgbm
from onnxmltools.convert.common.data_types import FloatTensorType

from . import config as cfg


def _rename_graph_output(graph, old: str, new: str) -> None:
    """把计算图中产出张量的名字从 old 改为 new（节点输出与图输出同步改）。

    参数：
        graph: ONNX GraphProto。
        old: 原张量名。
        new: 契约张量名（probabilities）。

    说明：
        ONNX 图输出只是对内部张量的引用；需同时修改产出节点与该图输出定义，
        改名后消费方（onnxruntime）按新名字取结果。
    """
    for node in graph.node:
        for i, name in enumerate(node.output):
            if name == old:
                node.output[i] = new
    for out in graph.output:
        if out.name == old:
            out.name = new


def _strip_zipmap(graph, contract_name: str) -> None:
    """删除分类器导出的 ZipMap 节点，使概率输出退化为原始 [None, 2] 张量。

    参数：
        graph: ONNX GraphProto。
        contract_name: 概率输出的契约名（probabilities）。

    说明：
        onnxmltools 的 LightGBM 分类器默认把概率包装成 ZipMap 字典序列；
        cBot 端契约要求原始 float 张量，因此删除 ZipMap 节点并直接输出其输入。
        若图中没有 ZipMap（已是原始张量），则什么都不做。
    """
    from onnx import TensorProto, helper

    zipmap_node = None
    for node in graph.node:
        if node.op_type == "ZipMap":
            zipmap_node = node
            break
    if zipmap_node is None:
        return  # 已是原始张量输出，无需处理

    prob_tensor = zipmap_node.input[0]  # ZipMap 的输入即 [N, 2] 概率张量
    # 移除 ZipMap 节点及其字典序列输出，同时丢弃不需要的 label 输出
    graph.node.remove(zipmap_node)
    keep = [
        out
        for out in graph.output
        if out.name not in set(zipmap_node.output) and out.name != "label"
    ]
    del graph.output[:]
    graph.output.extend(keep)
    # 把产出概率的节点输出改名为契约名，并注册为图输出（float32 [None, 2]）
    _rename_graph_output(graph, prob_tensor, contract_name)
    graph.output.append(helper.make_tensor_value_info(contract_name, TensorProto.FLOAT, [None, 2]))


def convert_and_save(model, n_features: int, out_path: str | Path) -> None:
    """把 sklearn 风格的 LightGBM 模型转换为 ONNX 并保存。

    参数：
        model: 已训练的 LGBMClassifier（sklearn API）。
        n_features: 输入特征数（冻结的 N_FEATURES）。
        out_path: 输出 .onnx 文件路径。

    说明：
        导出后概率输出统一改名为契约名 `probabilities`；
        其 [None, 2] 形状由 verify_roundtrip 实测验证。
    """
    import onnx

    initial_types = [(cfg.ONNX_INPUT_NAME, FloatTensorType([None, n_features]))]
    onx = convert_lightgbm(model, initial_types=initial_types)
    _strip_zipmap(onx.graph, cfg.ONNX_PROB_OUTPUT_NAME)
    onnx.save(onx, str(out_path))


def verify_roundtrip(
    onnx_path: str | Path, model, X: np.ndarray, tol: float = 1e-6
) -> dict:
    """用 ONNX Runtime 跑标准化黄金样本，与 sklearn 输出逐值比对。

    参数：
        onnx_path: 已导出的 .onnx 文件。
        model: 训练端 sklearn 模型（基准输出）。
        X: 标准化后的样本张量（float32）。
        tol: 最大允许绝对误差（设计文档 §9 一致性门禁：< 1e-6）。

    返回：
        dict: 输入/输出节点名、形状、最大绝对误差与一致性结论。

    说明：
        该检查是「训练端 / C# 端黄金样本一致性门禁」的训练端半边；
        C# 端半边在 cBot 实现阶段用同一批黄金样本重复执行。
    """
    import onnxruntime as ort

    sess = ort.InferenceSession(str(onnx_path), providers=["CPUExecutionProvider"])
    input_name = sess.get_inputs()[0].name
    output_names = [o.name for o in sess.get_outputs()]
    got = sess.run([cfg.ONNX_PROB_OUTPUT_NAME], {input_name: X.astype(np.float32)})[0]
    expect = model.predict_proba(X)[:, 1].reshape(-1, 1)
    # 只比较第 2 列（P=有效突破）；第 1 列是互补概率，不能整阵相减
    diff = float(np.max(np.abs(got[:, 1:] - expect)))
    return {
        "input_node": input_name,
        "output_nodes": output_names,
        "input_shape_declared": [
            d if isinstance(d, int) else str(d) for d in sess.get_inputs()[0].shape
        ],
        "prob_output_shape": list(got.shape),
        "max_abs_diff": diff,
        "consistent": bool(diff < tol),
    }
