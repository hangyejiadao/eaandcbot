/* app/chan-book-index.js */
/* Independent chapter guides and bibliographic locations. No source book text,
   competitor teaching copy, market prices or images are included. */
(function (root, factory) {
  'use strict';
  const value = factory();
  if (typeof module === 'object' && module.exports) module.exports = value;
  if (root) root.ChanBookIndex = value;
})(typeof window !== 'undefined' ? window : null, function () {
  'use strict';
  const edition = {
  "title": "缠中说禅：教你炒股票（2015配图校注整理本）",
  "edition": "中国宇航出版社，2015年2月第一版，配图校注整理本",
  "isbn": "978-7-5159-0884-7",
  "sourceId": "chanlun-compiled-2015",
  "originalEpubSha256": "f0032482d100b223b1e7c111fccae800204a0e5b954e1c6c3cf3db5b48d9997d",
  "registeredTextSha256": "017a0511efe46a200efbff657a180d61282d151d6999971d5851228ce4a714c2",
  "knowledgeBundleSha256": "784109af3df60843d085b3280e89403ab4d6072b758cd177b160146e171c1459",
  "summaryAttribution": "本站独立编写的导读，依据逐讲知识卡；不是原著逐字正文。",
  "sourceAttribution": "标题与章节范围据2015配图校注整理本登记记录；作者归属正文、编者点睛/微言/脚注和工程选择分别核对。",
  "scope": "提供全部108讲的标题、独立导读、适用范围与来源定位；不附原著全文或图像。整理本有删改与加图，不声称原博客逐字认证。"
};
  const chapters = [
  {
    "number": 1,
    "title": "不会赢钱的经济人，只是废人",
    "summary": "从跨行业成功者入市后的犹豫和追问，观察能力、身份与实际判断之间的差别。复盘笔记分别记事实和个人解释。",
    "boundary": "故事不能证明普遍收益规律；编者关于基本面因果的补充不作已证定理。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-001",
      "heading": "教你炒股票1 不会赢钱的经济人，只是废人 （2006-06-07 18:08:15）",
      "textRange": [
        8847,
        10577
      ],
      "authorEvidence": [
        {
          "location": "spine-010-block-00214",
          "start": 9884,
          "end": 9903
        }
      ],
      "knowledgeCardSha256": "f7993db5a7642692853a47f6fb8a934132b83ecc6bcf76fc83acd3c1331f0d15"
    }
  },
  {
    "number": 2,
    "title": "没有庄家，只有赢家和输家",
    "summary": "本讲反驳大资金总能主宰走势的想象。读图时先记实际结构，再判断自己是否在用幕后身份解释一切。",
    "boundary": "不表示不存在操纵行为；正文的围猎修辞不转成操作指令。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-002",
      "heading": "教你炒股票2 没有庄家，只有赢家和输家 （2006-06-07 22:41:27）",
      "textRange": [
        10577,
        11463
      ],
      "authorEvidence": [
        {
          "location": "spine-011-block-00233",
          "start": 11112,
          "end": 11131
        }
      ],
      "knowledgeCardSha256": "87f5d6025ff4cc4674cddcfa71863a0d526d0bf4d4a3f445688efa626c6e85b9"
    }
  },
  {
    "number": 3,
    "title": "你的喜好，就是你的陷阱",
    "summary": "辨认喜好、传闻和持仓情感怎样替代判断，区分当时条件与事后看出的多空陷阱。",
    "boundary": "没有给出自动识别陷阱的完整算法；整理图的周期标注存在冲突。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-003",
      "heading": "教你炒股票3 你的喜好，就是你的陷阱 （2006-06-09 17:03:48）",
      "textRange": [
        11463,
        12662
      ],
      "authorEvidence": [
        {
          "location": "spine-012-block-00243",
          "start": 11619,
          "end": 11644
        },
        {
          "location": "spine-012-block-00247",
          "start": 11985,
          "end": 12041
        }
      ],
      "knowledgeCardSha256": "840bc8371693014db1a48375f5f88e0e6f7055d8f8471868fe79bac3b1828a02"
    }
  },
  {
    "number": 4,
    "title": "什么是理性？今早买入N中工就是理性",
    "summary": "理性被放在当前参与模式、进展和结束条件中讨论。可练习写出自己观察的走势类型及切换条件。",
    "boundary": "新股交易只是历史故事，不能沿用为当前交易建议或通用结束判据。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-004",
      "heading": "教你炒股票4 什么是理性？今早买入N中工就是理性 （2006-06-19 21:41:14）",
      "textRange": [
        12662,
        13848
      ],
      "authorEvidence": [
        {
          "location": "spine-013-block-00262",
          "start": 12992,
          "end": 13043
        },
        {
          "location": "spine-013-block-00266",
          "start": 13416,
          "end": 13437
        }
      ],
      "knowledgeCardSha256": "e5eb23f4c122ea78d0dfaefe909a6e62305a57d6fc1631af8165ae58d236876b"
    }
  },
  {
    "number": 5,
    "title": "市场无须分析，只需观察和操作",
    "summary": "阅读重点是让已发生走势校正成见。把原判断、触发反证和修正原因按时点分别留下。",
    "boundary": "无须分析的修辞不取消后续推导；直觉没有可检验的训练完成标准。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-005",
      "heading": "教你炒股票5 市场无须分析，只需观察和操作 （2006-06-21 20:52:02）",
      "textRange": [
        13848,
        14732
      ],
      "authorEvidence": [
        {
          "location": "spine-014-block-00280",
          "start": 14195,
          "end": 14219
        }
      ],
      "knowledgeCardSha256": "356bab5f30dcdb8770e607d0b9d87fd00359e1afa4e5114ad6e0faff559c819f"
    }
  },
  {
    "number": 6,
    "title": "本ID是如何在五粮液、包钢权证上提款的",
    "summary": "借历史权证案例区分临界点、等待与所谓安全线。可以练习把介入前提和可能失效条件分别列出。",
    "boundary": "价差与发行方动机未证明无风险套利，不能照搬到当前证券。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-006",
      "heading": "教你炒股票6 本ID是如何在五粮液、包钢权证上提款的 （2006-10-24 12:45:16）",
      "textRange": [
        14732,
        16024
      ],
      "authorEvidence": [
        {
          "location": "spine-015-block-00292",
          "start": 15128,
          "end": 15155
        },
        {
          "location": "spine-015-block-00295",
          "start": 15396,
          "end": 15428
        }
      ],
      "knowledgeCardSha256": "9bde107d9061002ac856cbe3887ac91b0185a8e1ef32391b3db5ae2aa6988e12"
    }
  },
  {
    "number": 7,
    "title": "给赚了指数亏了钱的投资者一些忠告",
    "summary": "观察牛市故事中的轮动、突破、持有和退出思路，比较跟盘能力不同的人为何选择不同节奏。",
    "boundary": "历史均线筛选与退出经验不等于本项目买卖点规则，部分图文代码有错置。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-007",
      "heading": "教你炒股票7 给赚了指数亏了钱的投资者一些忠告 （2006-11-16 12:00:01）",
      "textRange": [
        16024,
        18924
      ],
      "authorEvidence": [
        {
          "location": "spine-016-block-00325",
          "start": 17686,
          "end": 17713
        },
        {
          "location": "spine-016-block-00322",
          "start": 17296,
          "end": 17334
        }
      ],
      "knowledgeCardSha256": "03d56df574bd2ee7f44105053b388b0c59ab866158b83c78cd93fae319696580"
    }
  },
  {
    "number": 8,
    "title": "选好临界点",
    "summary": "先规定可观察集合与筛选条件，再检查是否因怕错过而临时放宽。条件满足后也要继续核对变化。",
    "boundary": "符合筛选标准仍会失败，原文的失效比例没有样本支持。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-008",
      "heading": "教你炒股票8 选好临界点 ^{[1]} （2006-11-20 12:00:31）",
      "textRange": [
        18924,
        21116
      ],
      "authorEvidence": [
        {
          "location": "spine-017-block-00344",
          "start": 19429,
          "end": 19481
        },
        {
          "location": "spine-017-block-00350",
          "start": 20335,
          "end": 20373
        }
      ],
      "knowledgeCardSha256": "29fb962e1f1b340def7d0c7c26142646ca15e176a7832f5634fdc6528b9e9dca"
    }
  },
  {
    "number": 9,
    "title": "投资中的数学原则",
    "summary": "区分多个信号同时出现与多个真正独立的程序。复盘时检查共同价格输入是否造成相关性。",
    "boundary": "独立事件的概率乘积不能直接当有限次数的胜率保证。",
    "topics": [
      "divergence",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-009",
      "heading": "教你炒股票9 投资中的数学原则 （2006-11-22 12:00:00）",
      "textRange": [
        21116,
        23409
      ],
      "authorEvidence": [
        {
          "location": "spine-018-block-00370",
          "start": 21901,
          "end": 21931
        },
        {
          "location": "spine-018-block-00370",
          "start": 21947,
          "end": 21985
        }
      ],
      "knowledgeCardSha256": "9749b7eaf4cfb1d7814c50089228cf009ad3c0405498f39b26eea14dd7e13e37"
    }
  },
  {
    "number": 10,
    "title": "2005年6月，本ID为何时隔四年后重看股票",
    "summary": "用历史重新观察市场的故事，区分个人好恶、持仓理由与所选级别中的走势证据。",
    "boundary": "不同级别参与方式是风格选择；编者年份与正文不一致处保留。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-010",
      "heading": "教你炒股票10 2005年6月，本ID为何时隔四年后重看股票 （2006-11-24 12:02:50）",
      "textRange": [
        23409,
        25566
      ],
      "authorEvidence": [
        {
          "location": "spine-019-block-00395",
          "start": 24352,
          "end": 24371
        },
        {
          "location": "spine-019-block-00399",
          "start": 24838,
          "end": 24872
        }
      ],
      "knowledgeCardSha256": "3d4da6b1539f02955d6282efb2917b1f40f43288d340a3076be7677b493bbae8"
    }
  },
  {
    "number": 11,
    "title": "均线系统的应用",
    "summary": "均线用于相对分类：先定参数和观察尺度，再分多空、收敛与交叉缠绕，避免脱离参照谈强弱。",
    "boundary": "强弱收敛的模糊边界未完备量化，编者三均线方案不替代正文。",
    "topics": [
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-011",
      "heading": "教你炒股票11 均线系统的应用 （2006-11-29 12:00:00）",
      "textRange": [
        25566,
        27952
      ],
      "authorEvidence": [
        {
          "location": "spine-020-block-00415",
          "start": 26377,
          "end": 26399
        },
        {
          "location": "spine-020-block-00419",
          "start": 26787,
          "end": 26822
        }
      ],
      "knowledgeCardSha256": "1fbf4f626955247d4132b27e685c72e95c65787496c8a93377bc1451c75347f7"
    }
  },
  {
    "number": 12,
    "title": "均线买卖法则",
    "summary": "把均线买卖法放回其早期语境，比较第一次缠绕、中继与转折的不同风险。",
    "boundary": "当下无法预知哪次是最后缠绕；早期均线点类不能直接等同后期递归点类。",
    "topics": [
      "signals",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-012",
      "heading": "教你炒股票12 均线买卖法则 （2006-12-01 12:03:48）",
      "textRange": [
        27952,
        31147
      ],
      "authorEvidence": [
        {
          "location": "spine-021-block-00439",
          "start": 28005,
          "end": 28020
        },
        {
          "location": "spine-021-block-00448",
          "start": 29195,
          "end": 29215
        }
      ],
      "knowledgeCardSha256": "9726d66f85418efb19dc3bc325bbe9048786b83f3a76cf676bb0e75228847460"
    }
  },
  {
    "number": 13,
    "title": "不加防护的操作不是好操作",
    "summary": "检查原先参与逻辑是否仍成立，而不是只盯账户盈亏。练习记录假设被否定后如何重新观察。",
    "boundary": "本讲是均线假设的防护，不把它的退出表述覆盖后期所有二类点定义。",
    "topics": [
      "signals",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-013",
      "heading": "教你炒股票13 不加防护的操作不是好操作 （2006-12-04 12:08:28）",
      "textRange": [
        31147,
        32974
      ],
      "authorEvidence": [
        {
          "location": "spine-022-block-00476",
          "start": 31664,
          "end": 31689
        },
        {
          "location": "spine-022-block-00477",
          "start": 31707,
          "end": 31740
        }
      ],
      "knowledgeCardSha256": "3ac8202d5fb4c6795886bc00817e851ca6ada2192dc1e6c41e2f4a9738d15dbd"
    }
  },
  {
    "number": 14,
    "title": "喝茅台的高潮程序",
    "summary": "从周线到日线的历史示范理解多尺度观察及持有、短差的不同任务，再核对本产品周期与级别。",
    "boundary": "早期用周日周期近似级别；整理图年份和复权价格不能静默合并。",
    "topics": [
      "timeframe",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-014",
      "heading": "教你炒股票14 喝茅台的高潮程序 （2006-12-05 11:35:20）",
      "textRange": [
        32974,
        36171
      ],
      "authorEvidence": [
        {
          "location": "spine-023-block-00514",
          "start": 34144,
          "end": 34171
        },
        {
          "location": "spine-023-block-00522",
          "start": 34702,
          "end": 34747
        }
      ],
      "knowledgeCardSha256": "289ae8e75a2264fd39d35d9f0943449c462426c7b65136e035cf22a800f6ab47"
    }
  },
  {
    "number": 15,
    "title": "没有趋势，没有背驰",
    "summary": "先给走势与比较对象定级，再区分闭合均线面积和实时平均力度；注意等待完成带来的滞后。",
    "boundary": "未完面积估计不是最终测量，弱强收敛的完整边界尚不明确。",
    "topics": [
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-015",
      "heading": "教你炒股票15 没有趋势，没有背驰 （2006-12-08 11:55:57）",
      "textRange": [
        36171,
        38542
      ],
      "authorEvidence": [
        {
          "location": "spine-024-block-00562",
          "start": 37350,
          "end": 37366
        },
        {
          "location": "spine-024-block-00565",
          "start": 37466,
          "end": 37500
        }
      ],
      "knowledgeCardSha256": "8155a92ceec336d036903b0fcc63a7255515bca069abad22dfc1d43cd7534e85"
    }
  },
  {
    "number": 16,
    "title": "中小资金的高效买卖法",
    "summary": "追踪作者怎样逐步收窄到特定跌转涨模式，并为盘整出现后设不同响应。",
    "boundary": "这是限定风格的程序，不表示其他模式无效；原文盈利断言未计费用验证。",
    "topics": [
      "signals",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-016",
      "heading": "教你炒股票16 中小资金的高效买卖法 （2006-12-14 12:06:47）",
      "textRange": [
        38542,
        41990
      ],
      "authorEvidence": [
        {
          "location": "spine-025-block-00607",
          "start": 40233,
          "end": 40256
        },
        {
          "location": "spine-025-block-00609",
          "start": 40285,
          "end": 40303
        }
      ],
      "knowledgeCardSha256": "800c4bf23f6835ef0cb4214b8228f61e4fa3ff8067e5ad0c9f11742f51fa5cf6"
    }
  },
  {
    "number": 17,
    "title": "走势终完美",
    "summary": "从完成走势、次级构成和中枢的递归关系入手，理解为什么当下延续与完成仍需证据。",
    "boundary": "三K最低近似不能直接冒充三个完整次级走势；理论安全措辞不是现实保证。",
    "topics": [
      "center",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-017",
      "heading": "教你炒股票17 走势终完美 （2006-12-18 11:52:42）",
      "textRange": [
        41990,
        46712
      ],
      "authorEvidence": [
        {
          "location": "spine-026-block-00641",
          "start": 42302,
          "end": 42318
        },
        {
          "location": "spine-026-block-00657",
          "start": 43641,
          "end": 43685
        }
      ],
      "knowledgeCardSha256": "3b03463462def8bac20d7b7776c90d8f078ddc244eec4fbe044241989edf3431"
    }
  },
  {
    "number": 18,
    "title": "基本概念以及定理",
    "summary": "分别核对中枢核心交集、延伸、连接与破坏，避免数到三段或两个中枢就宣告走势终结。",
    "boundary": "脚注的日线三笔只是近似；完整性要由相应层次的证据支持。",
    "topics": [
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-018",
      "heading": "教你炒股票18 基本概念以及定理 （2006-12-26 15:05:58）",
      "textRange": [
        46712,
        50632
      ],
      "authorEvidence": [
        {
          "location": "spine-027-block-00710",
          "start": 47050,
          "end": 47089
        },
        {
          "location": "spine-027-block-00750",
          "start": 49571,
          "end": 49636
        }
      ],
      "knowledgeCardSha256": "b05bd2285bd11a15668dd41fa869c2d5a9fb053e1ad3bd53bf34aee30996d4fa"
    }
  },
  {
    "number": 19,
    "title": "学习缠中说禅技术分析理论的关键",
    "summary": "按定义和反证学习中枢与分类，先问市场正在做什么，再检视既有指标和个人预设。",
    "boundary": "公开信息仍有质量缺口，作者对其他理论的论战不等于严格反驳。",
    "topics": [
      "center",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-019",
      "heading": "教你炒股票19 学习缠中说禅技术分析理论的关键 （2006-12-27 15:18:10）",
      "textRange": [
        50632,
        52901
      ],
      "authorEvidence": [
        {
          "location": "spine-028-block-00775",
          "start": 52005,
          "end": 52036
        },
        {
          "location": "spine-028-block-00781",
          "start": 52409,
          "end": 52439
        }
      ],
      "knowledgeCardSha256": "4d09a64d7eecef932a1de5b0963934637ed319da29921e9317ce49fd2dadada7"
    }
  },
  {
    "number": 20,
    "title": "走势中枢级别扩张及第三类买卖点",
    "summary": "分开观察原中枢延伸、同级新生及外围重叠扩张；三类点绑定具体中枢、完整离开与首次回试。",
    "boundary": "边界相等须结合后续54讲核对；外围和核心不可互换，也不能跳过第一次回试。",
    "topics": [
      "center",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-020",
      "heading": "教你炒股票20 走势中枢级别扩张及第三类买卖点 （2007-01-05 15:23:22）",
      "textRange": [
        52901,
        56312
      ],
      "authorEvidence": [
        {
          "location": "spine-029-block-00799",
          "start": 53518,
          "end": 53559
        },
        {
          "location": "spine-029-block-00814",
          "start": 54811,
          "end": 54859
        }
      ],
      "knowledgeCardSha256": "9f3a54a7394f4265d13d0d2103b12f77f515dd874993682f06e02c393fea72a3"
    }
  },
  {
    "number": 21,
    "title": "缠中说禅买卖点分析的完备性",
    "summary": "理解一二三类点各自的结构位置，尤其二三类可能同点而仍要分别说明依据。",
    "boundary": "完备性和安全的理论表述没有独立收益证明，不能抹去识别及执行风险。",
    "topics": [
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-021",
      "heading": "教你炒股票21 缠中说禅买卖点分析的完备性 （2007-01-09 15:03:58）",
      "textRange": [
        56312,
        59936
      ],
      "authorEvidence": [
        {
          "location": "spine-030-block-00843",
          "start": 56563,
          "end": 56593
        },
        {
          "location": "spine-030-block-00860",
          "start": 58042,
          "end": 58068
        }
      ],
      "knowledgeCardSha256": "727948ad5e9f2970abc3a685db50247852fb763d6b8cc30d4456bd320555a86e"
    }
  },
  {
    "number": 22,
    "title": "将8亿大米装到5个庄家的肚里",
    "summary": "从大资金叙事中提出容量、期限与快速变现等审阅问题，区分匿名正文和整理图的后加实名。",
    "boundary": "故事未独立认证，不提供盘口干预或针对他人的资金操作方法。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-022",
      "heading": "教你炒股票22 将8亿大米装到5个庄家的肚里 （2007-01-11 15:10:32）",
      "textRange": [
        59936,
        63589
      ],
      "authorEvidence": [
        {
          "location": "spine-031-block-00885",
          "start": 60055,
          "end": 60076
        },
        {
          "location": "spine-031-block-00916",
          "start": 62450,
          "end": 62477
        }
      ],
      "knowledgeCardSha256": "3a480a3dd5175e0ec0ce46e57304023db4c7ff1460bd0c8b77867964f1d25092"
    }
  },
  {
    "number": 23,
    "title": "市场与人生",
    "summary": "把技术理解、执行差异与个人生活目标分开，思考复盘是否被贪恐和注意力消耗左右。",
    "boundary": "哲学与修养是价值表达，不保证提高收益，也不要求宗教实践。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-023",
      "heading": "教你炒股票23 市场与人生 （2007-01-15 15:50:11）",
      "textRange": [
        63589,
        64793
      ],
      "authorEvidence": [
        {
          "location": "spine-032-block-00941",
          "start": 64203,
          "end": 64225
        },
        {
          "location": "spine-032-block-00941",
          "start": 64298,
          "end": 64330
        }
      ],
      "knowledgeCardSha256": "4b17138930f588524168a69ada0f34cf42adf3ff591f732366eedf9ac04e56f3"
    }
  },
  {
    "number": 24,
    "title": "MACD对背弛的辅助判断",
    "summary": "用结构窗口理解MACD的辅助作用，分开趋势背驰、盘整比较以及尚未完成时的估计。",
    "boundary": "柱面积和黄白线都要放回结构；实时倍乘近似及高成功率说法未获独立验证。",
    "topics": [
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-024",
      "heading": "教你炒股票24 MACD对背弛的辅助判断 （2007-01-18 15:02:43）",
      "textRange": [
        64793,
        68139
      ],
      "authorEvidence": [
        {
          "location": "spine-033-block-00957",
          "start": 65387,
          "end": 65429
        },
        {
          "location": "spine-033-block-00957",
          "start": 65480,
          "end": 65529
        }
      ],
      "knowledgeCardSha256": "7a09d16054fd3ea41368fe3e1f05e921b4bd1183ed72f36634721f5ef6c9a92e"
    }
  },
  {
    "number": 25,
    "title": "缠绕、MACD，背弛，中枢",
    "summary": "特别辨认均线缠绕与中枢的不同，并观察快市、单价连续成交为何使常规MACD读法失真。",
    "boundary": "指标是辅助；个案参数与柱形例外不能直接改写成统一确认算法。",
    "topics": [
      "divergence",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-025",
      "heading": "教你炒股票25 缠绕、MACD，背弛，中枢 （2007-01-23 15:13:13）",
      "textRange": [
        68139,
        71601
      ],
      "authorEvidence": [
        {
          "location": "spine-034-block-00996",
          "start": 68184,
          "end": 68201
        },
        {
          "location": "spine-034-block-00996",
          "start": 68224,
          "end": 68263
        }
      ],
      "knowledgeCardSha256": "3063f30890b84edca5a1a93d5be7ed3c77368ae4b7ba9b7b354a4b2595bbd4a6"
    }
  },
  {
    "number": 26,
    "title": "市场风险如何回避",
    "summary": "检查交易能否继续、记录是否有效以及资金期限，再理解固定股数做差价与累计净投入。",
    "boundary": "负账面成本不消除剩余市值风险；永久停牌、到期压力和交易撤销是适用边界。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-026",
      "heading": "教你炒股票26 市场风险如何回避 （2007-01-30 15:09:57）",
      "textRange": [
        71601,
        76511
      ],
      "authorEvidence": [
        {
          "location": "spine-035-block-01038",
          "start": 71870,
          "end": 71900
        },
        {
          "location": "spine-035-block-01045",
          "start": 72609,
          "end": 72638
        }
      ],
      "knowledgeCardSha256": "15209bb8dba2cc1560a5048e2827194de310be2cdf70f9a4e33789717f02bc12"
    }
  },
  {
    "number": 27,
    "title": "盘整背驰与历史性底部",
    "summary": "先区别单中枢盘整比较与同级趋势背驰，再沿选定末段逐层收窄内部观察。",
    "boundary": "级别不能无限细分；不能保证唯一最低点，也不把类一买写成标准一类点。",
    "topics": [
      "divergence",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-027",
      "heading": "教你炒股票27 盘整背驰与历史性底部 （2007-02-02 15:11:27）",
      "textRange": [
        76511,
        80326
      ],
      "authorEvidence": [
        {
          "location": "spine-036-block-01082",
          "start": 76804,
          "end": 76840
        },
        {
          "location": "spine-036-block-01084",
          "start": 77130,
          "end": 77150
        }
      ],
      "knowledgeCardSha256": "d2f956ac9dc56c71bd3f8dc719948c075175bd6f98c90694220f3801b9f3ca3d"
    }
  },
  {
    "number": 28,
    "title": "下一目标：摧毁基金",
    "summary": "把基金评论拆成历史立场与资金机制问题，关注赎回、资金期限和持有期限是否匹配。",
    "boundary": "关于基金法律性质与必然崩溃的修辞未经认证，不作为当代事实或干预策略。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-028",
      "heading": "教你炒股票28 下一目标：摧毁基金 （2007-02-06 15:04:50）",
      "textRange": [
        80326,
        82984
      ],
      "authorEvidence": [
        {
          "location": "spine-037-block-01125",
          "start": 80771,
          "end": 80808
        },
        {
          "location": "spine-037-block-01127",
          "start": 81016,
          "end": 81049
        }
      ],
      "knowledgeCardSha256": "325770cf686a79489e9cb29d1a6f6bf34e29c17b6830fe0a458dd4ffa5e3317c"
    }
  },
  {
    "number": 29,
    "title": "转折的力度与级别",
    "summary": "在确定趋势背驰的前提下区分扩张、较大盘整和反趋势，并把末中枢外围高低点与核心区间分开。",
    "boundary": "最弱回拉边界不能偷换成中枢下沿或上沿；原前提未成立时不套用后果。",
    "topics": [
      "divergence",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-029",
      "heading": "教你炒股票29 转折的力度与级别 （2007-02-09 15:08:08）",
      "textRange": [
        82984,
        87667
      ],
      "authorEvidence": [
        {
          "location": "spine-038-block-01154",
          "start": 83628,
          "end": 83667
        },
        {
          "location": "spine-038-block-01171",
          "start": 85230,
          "end": 85266
        }
      ],
      "knowledgeCardSha256": "e808c6a13ffd2bc39d3bc076eaa021272b4b3d590e51a6107b612f0987cf8590"
    }
  },
  {
    "number": 30,
    "title": "缠中说禅理论的绝对性",
    "summary": "列出交易延续、不可撤改和参与者非完全趋同等理论前提，观察突发变化如何要求重新检视原结构。",
    "boundary": "理论自称绝对有效不是已完成数学证明；力学和修行比喻没有可计算变量。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-030",
      "heading": "教你炒股票30 缠中说禅理论的绝对性 （2007-02-13 15:07:02）",
      "textRange": [
        87667,
        92328
      ],
      "authorEvidence": [
        {
          "location": "spine-039-block-01200",
          "start": 88489,
          "end": 88510
        },
        {
          "location": "spine-039-block-01213",
          "start": 89562,
          "end": 89600
        }
      ],
      "knowledgeCardSha256": "fee53f5a8739c3bafecfde1dbf94be5c4ac3f627078d2b2b070bcca6205714f7"
    }
  },
  {
    "number": 31,
    "title": "资金管理最稳固的基础",
    "summary": "通过现金流区分固定投入、降低净成本与回收本金，检查是否在下跌中不断新增计划外资金。",
    "boundary": "零净投入不等于零风险；税费、强平和剩余市值都不能省略。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-031",
      "heading": "教你炒股票31 资金管理最稳固的基础 （2007-02-15 15:16:12）",
      "textRange": [
        92328,
        95678
      ],
      "authorEvidence": [
        {
          "location": "spine-040-block-01257",
          "start": 93997,
          "end": 94035
        },
        {
          "location": "spine-040-block-01260",
          "start": 94363,
          "end": 94395
        }
      ],
      "knowledgeCardSha256": "0416ff47c0e8923ebd9d1913b771a3afd0348be1e9f4b1635cd81171b6c11894"
    }
  },
  {
    "number": 32,
    "title": "走势的当下与投资者的思维方式",
    "summary": "围绕正在形成的中枢按条件响应，不预先补齐a、B或c，练习给未来分支留下未发生状态。",
    "boundary": "正文与编者关于连接必有的措辞不同，不能把未来模板倒填为已知。",
    "topics": [
      "center",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-032",
      "heading": "教你炒股票32 走势的当下与投资者的思维方式 （2007-02-28 08:44:37）",
      "textRange": [
        95678,
        100109
      ],
      "authorEvidence": [
        {
          "location": "spine-041-block-01292",
          "start": 96996,
          "end": 97015
        },
        {
          "location": "spine-041-block-01298",
          "start": 97616,
          "end": 97645
        }
      ],
      "knowledgeCardSha256": "372e80c24f03e5627818ece05bad61d5799792cf1ca205ae3adbdeb8cca7fe16"
    }
  },
  {
    "number": 33,
    "title": "走势的多义性",
    "summary": "认识重组、采样精度与合法多视角带来的多义性，始终写明采用的参考中枢和时间顺序。",
    "boundary": "K线周期是观察近似，不能保证等于理论级别；指数也不能直接代替个股。",
    "topics": [
      "timeframe",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-033",
      "heading": "教你炒股票33 走势的多义性 （2007-03-02 15:20:37）",
      "textRange": [
        100109,
        104731
      ],
      "authorEvidence": [
        {
          "location": "spine-042-block-01334",
          "start": 100750,
          "end": 100794
        },
        {
          "location": "spine-042-block-01346",
          "start": 101860,
          "end": 101886
        }
      ],
      "knowledgeCardSha256": "1112abd133d21f82a0215bffa3e2287fd5d076a4aa89aee49aa716599dfe3049"
    }
  },
  {
    "number": 34,
    "title": "宁当面首，莫成怨男",
    "summary": "把当下理解为与自己级别和资源匹配的观察范围，复盘旧亏损和情绪是否绑住了当前判断。",
    "boundary": "激烈比喻不用于给用户贴标签；正文没有支持归零概率的模型。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-034",
      "heading": "教你炒股票34 宁当面首，莫成怨男 （2007-03-07 15:09:54）",
      "textRange": [
        104731,
        106627
      ],
      "authorEvidence": [
        {
          "location": "spine-043-block-01388",
          "start": 106032,
          "end": 106071
        },
        {
          "location": "spine-043-block-01388",
          "start": 106145,
          "end": 106171
        }
      ],
      "knowledgeCardSha256": "ec11b7ecd71164d46932aaf6a8347ba85495a8e46dd610b9669e7940b581a7ca"
    }
  },
  {
    "number": 35,
    "title": "给基础差的同学补补课",
    "summary": "分清严格逐笔递归与便于观察的周期近似，用结合律整理层级并保留原有时间顺序。",
    "boundary": "不能把三个一分K当三个完整一分走势；小级点不充分保证大级转折。",
    "topics": [
      "timeframe",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-035",
      "heading": "教你炒股票35 给基础差的同学补补课 （2007-03-09 11:51:34）",
      "textRange": [
        106627,
        110347
      ],
      "authorEvidence": [
        {
          "location": "spine-044-block-01401",
          "start": 106886,
          "end": 106909
        },
        {
          "location": "spine-044-block-01412",
          "start": 108325,
          "end": 108360
        }
      ],
      "knowledgeCardSha256": "e9b8e436ee54e089ba9ed838a0cebe8defefba68750b8bf29b0d09ec6b075459"
    }
  },
  {
    "number": 36,
    "title": "走势类型连接结合性的简单运用",
    "summary": "合法重组后同步更新中枢身份和边界，区别小级三类点与所论大级别三类点。",
    "boundary": "不能事后选择最有利边界；未完成后缀和图文数字疑点保留。",
    "topics": [
      "center",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-036",
      "heading": "教你炒股票36 走势类型连接结合性的简单运用 （2007-03-13 09:00:49）",
      "textRange": [
        110347,
        114449
      ],
      "authorEvidence": [
        {
          "location": "spine-045-block-01441",
          "start": 110984,
          "end": 111009
        },
        {
          "location": "spine-045-block-01458",
          "start": 112600,
          "end": 112630
        }
      ],
      "knowledgeCardSha256": "82cb14208e65d41ca1159629bd28059ded07ab8ff468c804ab5f6f294c9c2c16"
    }
  },
  {
    "number": 37,
    "title": "背驰的再分辨",
    "summary": "背驰资格先核同级独立中枢、末段新极值及内部归属，再比较b与c，不把任何五段图都叫趋势背驰。",
    "boundary": "不同级中枢不能硬配；完整历史配图包含后发信息，不能当实时证据。",
    "topics": [
      "divergence",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-037",
      "heading": "教你炒股票37 背驰的再分辨 （2007-03-16 11:51:32）",
      "textRange": [
        114449,
        116309
      ],
      "authorEvidence": [
        {
          "location": "spine-046-block-01480",
          "start": 114545,
          "end": 114580
        },
        {
          "location": "spine-046-block-01486",
          "start": 115041,
          "end": 115059
        }
      ],
      "knowledgeCardSha256": "4dc1c2d343444b9bedf742f16f03f80ccadb205e32c21862165f350bb1a62c0d"
    }
  },
  {
    "number": 38,
    "title": "走势类型连接的同级别分解",
    "summary": "固定操作级别后观察同级分解与一般分解的差别，再按向上、向下分支检查节奏。",
    "boundary": "未展开的唯一性和收益断言不是测试结论；完成箭头不等于当时可知时间。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-038",
      "heading": "教你炒股票38 走势类型连接的同级别分解 （2007-03-21 15:23:21）",
      "textRange": [
        116309,
        119233
      ],
      "authorEvidence": [
        {
          "location": "spine-047-block-01511",
          "start": 116862,
          "end": 116895
        },
        {
          "location": "spine-047-block-01514",
          "start": 117216,
          "end": 117240
        }
      ],
      "knowledgeCardSha256": "df826e1d63f6c567f80cacecc01cd7e49c8219f8dd095bc09d2b5ad21f4a10b0"
    }
  },
  {
    "number": 39,
    "title": "同级别分解再研究",
    "summary": "按同向段的先后关系持续比较，分别记录减弱、继续保持和阈值被破后出现的转折。",
    "boundary": "不得给未完成段提前赋最终力度；同向索引及上下镜像必须一致。",
    "topics": [
      "divergence",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-039",
      "heading": "教你炒股票39 同级别分解再研究 （2007-03-23 15:16:51）",
      "textRange": [
        119233,
        121574
      ],
      "authorEvidence": [
        {
          "location": "spine-048-block-01550",
          "start": 120396,
          "end": 120433
        },
        {
          "location": "spine-048-block-01550",
          "start": 120494,
          "end": 120510
        }
      ],
      "knowledgeCardSha256": "5480060841a8dace8e16713dcabceff4094e19ca0befb3abd7c764050ffc9578"
    }
  },
  {
    "number": 40,
    "title": "同级别分解的多重赋格",
    "summary": "观察何时已有更高层中枢及完整分解足以支持换挡，并衡量资金、时间和操作复杂度。",
    "boundary": "短期涨幅不能自动升级级别；音乐赋格是类比，图中文字疑点不作规则。",
    "topics": [
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-040",
      "heading": "教你炒股票40 同级别分解的多重赋格 （2007-03-27 12:53:22）",
      "textRange": [
        121574,
        123241
      ],
      "authorEvidence": [
        {
          "location": "spine-049-block-01569",
          "start": 121724,
          "end": 121747
        },
        {
          "location": "spine-049-block-01571",
          "start": 121875,
          "end": 121908
        }
      ],
      "knowledgeCardSha256": "1768623ef5ee6e982220957ed42adaf527a15178e1a423a5426f1e00f27dfa8d"
    }
  },
  {
    "number": 41,
    "title": "没有节奏，只有死",
    "summary": "把每次观察写成何级、何类、处于什么大背景及哪些中枢，复盘恐惧和贪婪是否改变节奏。",
    "boundary": "小级别逆向不自动改变大级方向；作者的训练尺度不是对所有账户的统一建议。",
    "topics": [
      "signals",
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-041",
      "heading": "教你炒股票41 没有节奏，只有死 （2007-03-30 15:17:22）",
      "textRange": [
        123241,
        125387
      ],
      "authorEvidence": [
        {
          "location": "spine-050-block-01593",
          "start": 123761,
          "end": 123785
        },
        {
          "location": "spine-050-block-01597",
          "start": 124004,
          "end": 124023
        }
      ],
      "knowledgeCardSha256": "0719a79cd42642869b01880f5001a54513b6fac2c4e3207739daa50cb487fbc7"
    }
  },
  {
    "number": 42,
    "title": "有些人是不适合参与市场的",
    "summary": "将听消息、认错不改、过度分散和情绪跟随等行为写入复盘，比较实际行为与事前规则。",
    "boundary": "原文是行为提醒而非人格诊断；编者训练场表述与正文先离场建议存在张力。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-042",
      "heading": "教你炒股票42 有些人是不适合参与市场的 （2007-04-04 15:31:30）",
      "textRange": [
        125387,
        127488
      ],
      "authorEvidence": [
        {
          "location": "spine-051-block-01625",
          "start": 126054,
          "end": 126068
        },
        {
          "location": "spine-051-block-01625",
          "start": 126068,
          "end": 126086
        }
      ],
      "knowledgeCardSha256": "fcd25523113c138a30352e3163277349e9bbb5690c6584d05fb481ce0f4150ce"
    }
  },
  {
    "number": 43,
    "title": "有关背驰的补习课",
    "summary": "分开已确认同级背驰、只是进入背驰段以及小级变化引出大级重组的不同条件链。",
    "boundary": "小级背驰可能被延伸摆脱，不能把可能回到旧中枢改成必然。",
    "topics": [
      "divergence",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-043",
      "heading": "教你炒股票43 有关背驰的补习课 （2007-04-06 15:31:28）",
      "textRange": [
        127488,
        130243
      ],
      "authorEvidence": [
        {
          "location": "spine-052-block-01645",
          "start": 127528,
          "end": 127557
        },
        {
          "location": "spine-052-block-01654",
          "start": 128408,
          "end": 128422
        }
      ],
      "knowledgeCardSha256": "efa120ced76709c279a1bb2a26ae29932481910f63bbc64e41bf1b8de5d4ccd9"
    }
  },
  {
    "number": 44,
    "title": "小级别背驰引发大级别转折",
    "summary": "把小转大的最后次级中枢第三类点作为必要条件单列，继续观察是否真正影响大结构。",
    "boundary": "必要不等于充分；出现小级三类点仍不能保证回到大中枢。",
    "topics": [
      "timeframe",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-044",
      "heading": "教你炒股票44 小级别背驰引发大级别转折 （2007-04-10 15:23:46）",
      "textRange": [
        130243,
        132563
      ],
      "authorEvidence": [
        {
          "location": "spine-053-block-01688",
          "start": 130802,
          "end": 130823
        },
        {
          "location": "spine-053-block-01685",
          "start": 130631,
          "end": 130672
        }
      ],
      "knowledgeCardSha256": "5eca085fded50b7cc32afc33f799f6e0ee33890a37525f274f51e9da29f743dd"
    }
  },
  {
    "number": 45,
    "title": "持股与持币，两种最基本的操作",
    "summary": "把等待也纳入观察程序，区分已具备结束可能与实际已经结束，并用分支代替单一路径预测。",
    "boundary": "三个次级走势结束不自动表示整个走势终结，后来的三卖不能倒填早期。",
    "topics": [
      "center",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-045",
      "heading": "教你炒股票45 持股与持币，两种最基本的操作 （2007-04-12 15:39:04）",
      "textRange": [
        132563,
        134281
      ],
      "authorEvidence": [
        {
          "location": "spine-054-block-01711",
          "start": 132891,
          "end": 132907
        },
        {
          "location": "spine-054-block-01713",
          "start": 133095,
          "end": 133121
        }
      ],
      "knowledgeCardSha256": "6849ca6b0f610a58ba71b346affd25b642f3f572a709ffaada6af445ce19de36"
    }
  },
  {
    "number": 46,
    "title": "每日走势的分类",
    "summary": "了解八根30分钟K的日内辅助分类，按当时重叠关系区分平衡、双区间与无重叠情形。",
    "boundary": "这是临时三K模型，不代替正式递归中枢；经验概率和图示根数另保留。",
    "topics": [
      "center",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-046",
      "heading": "教你炒股票46 每日走势的分类 （2007-04-18 15:36:09）",
      "textRange": [
        134281,
        136380
      ],
      "authorEvidence": [
        {
          "location": "spine-055-block-01732",
          "start": 134372,
          "end": 134397
        },
        {
          "location": "spine-055-block-01733",
          "start": 134431,
          "end": 134458
        }
      ],
      "knowledgeCardSha256": "6a72410487e97bb1190fd081341b6512a2e653b3e63ee4727a95d1846731f584"
    }
  },
  {
    "number": 47,
    "title": "2007年4月19日行情分析",
    "summary": "跟随历史案例逐时新增证据，理解一种日型怎样被当时事实排除，再选合适指标窗口看比较段。",
    "boundary": "当天案例不是超短线许可，后验完整图与低于本产品来源的细节不能补造。",
    "topics": [
      "replay",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-047",
      "heading": "教你炒股票47 2007年4月19日行情分析 （2007-04-20 08:51:58）",
      "textRange": [
        136380,
        140369
      ],
      "authorEvidence": [
        {
          "location": "spine-056-block-01790",
          "start": 137668,
          "end": 137690
        },
        {
          "location": "spine-056-block-01791",
          "start": 137730,
          "end": 137757
        }
      ],
      "knowledgeCardSha256": "ca0e23958b37ab8f815c2373378b024964f18efdeeed173bea429db4001993cc"
    }
  },
  {
    "number": 48,
    "title": "牛市行情中的暴跌",
    "summary": "在暴跌故事中核对所属级别、持有逻辑和回收现金，分开失去头寸的机会成本与账户风险。",
    "boundary": "历史牛市判断和零成本无风险说法不作当代安全承诺。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-048",
      "heading": "教你炒股票48 牛市行情中的暴跌 （2007-04-24 08:52:02）",
      "textRange": [
        140369,
        142222
      ],
      "authorEvidence": [
        {
          "location": "spine-057-block-01821",
          "start": 140730,
          "end": 140747
        },
        {
          "location": "spine-057-block-01825",
          "start": 141002,
          "end": 141026
        }
      ],
      "knowledgeCardSha256": "963163d9e210202c636b2acab0eb226a244645e332581aa911658004bcf04019"
    }
  },
  {
    "number": 49,
    "title": "利润率最大的操作模式",
    "summary": "以最后中枢为参照，分内外位置以及有无三类点，分别列出震荡、移动和新结构的观察条件。",
    "boundary": "最优利润率断言及不远等描述未量化，不能直接套成全仓程序。",
    "topics": [
      "center",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-049",
      "heading": "教你炒股票49 利润率最大的操作模式 （2007-04-26 08:16:56）",
      "textRange": [
        142222,
        146718
      ],
      "authorEvidence": [
        {
          "location": "spine-058-block-01844",
          "start": 142893,
          "end": 142911
        },
        {
          "location": "spine-058-block-01848",
          "start": 143207,
          "end": 143244
        }
      ],
      "knowledgeCardSha256": "aadb4cd9823de0fd59dd5fe0e236ffc68b50fdf902f21b994862ca1883776fc2"
    }
  },
  {
    "number": 50,
    "title": "操作中的一些细节问题",
    "summary": "先选结构和前后比较段，再选便于观察的MACD图周期；先静态读图，再用记录检验当下理解。",
    "boundary": "指标周期不等于走势级别，跨采样等价和保证盈利均未独立证明。",
    "topics": [
      "divergence",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-050",
      "heading": "教你炒股票50 操作中的一些细节问题 （2007-04-27 08:42:51）",
      "textRange": [
        146718,
        149197
      ],
      "authorEvidence": [
        {
          "location": "spine-059-block-01895",
          "start": 147049,
          "end": 147066
        },
        {
          "location": "spine-059-block-01897",
          "start": 147256,
          "end": 147301
        }
      ],
      "knowledgeCardSha256": "1fa87607e9444ec80b0367d0e3d56200449a18029ed99564eef853401b9e89ab"
    }
  },
  {
    "number": 51,
    "title": "短线股评荐股者的传销把戏",
    "summary": "区分荐股后的自反馈买量与预测能力，检查传播、选择性展示和统一起止口径。",
    "boundary": "传播叙事与自报涨幅不能当完整业绩；不构造外发荐股或抬轿流程。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-051",
      "heading": "教你炒股票51 短线股评荐股者的传销把戏 （2007-05-09 08:30:16）",
      "textRange": [
        149197,
        152165
      ],
      "authorEvidence": [
        {
          "location": "spine-060-block-01921",
          "start": 149548,
          "end": 149577
        },
        {
          "location": "spine-060-block-01922",
          "start": 149743,
          "end": 149761
        }
      ],
      "knowledgeCardSha256": "c4d046e1f4caa4f60cbe91a789478e311990ee50ed4befa706c73df359e8b3b4"
    }
  },
  {
    "number": 52,
    "title": "炒股票就是真正的学佛",
    "summary": "阅读可分类与不可预知的区别，让选定级别下的结构边界成为反应参照。",
    "boundary": "关于背驰与后续级别的不等号有源内冲突，佛学类比不替代形式证明。",
    "topics": [
      "timeframe",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-052",
      "heading": "教你炒股票52 炒股票就是真正的学佛 （2007-05-18 08:49:05）",
      "textRange": [
        152165,
        154110
      ],
      "authorEvidence": [
        {
          "location": "spine-061-block-01951",
          "start": 152460,
          "end": 152483
        },
        {
          "location": "spine-061-block-01960",
          "start": 153378,
          "end": 153393
        }
      ],
      "knowledgeCardSha256": "1955f1e89850fcf10eb7b423a99c09f49b412098ff425c119acbb628a8c431c8"
    }
  },
  {
    "number": 53,
    "title": "三类买卖点的再分辨",
    "summary": "各类点都要带中枢、参考层级和完整组成，特别留意小转大中的二类路径以及显微镜的切换。",
    "boundary": "早期用线段抽象完整走势不等于本产品初始化线段已是完整次级走势。",
    "topics": [
      "signals",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-053",
      "heading": "教你炒股票53 三类买卖点的再分辨 （2007-05-23 08:47:18）",
      "textRange": [
        154110,
        156626
      ],
      "authorEvidence": [
        {
          "location": "spine-062-block-01978",
          "start": 154845,
          "end": 154858
        },
        {
          "location": "spine-062-block-01982",
          "start": 155055,
          "end": 155070
        }
      ],
      "knowledgeCardSha256": "a7583f9903bf97ca7d19ce992b89abff2db7adf58141bfb08bd5f06f62aff7b7"
    }
  },
  {
    "number": 54,
    "title": "一个具体走势的分析——图解分析示范（一）",
    "summary": "用具体分解练习中枢等界、首次回试和合法重组；同一个点须连同所指中枢一起命名。",
    "boundary": "触边和不触边不同；排版或指称疑点不自行修成算法，也不把后加图当原图。",
    "topics": [
      "signals",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-054",
      "heading": "教你炒股票54 一个具体走势的分析——图解分析示范（一） （2007-05-24 01:37:31）",
      "textRange": [
        156626,
        161642
      ],
      "authorEvidence": [
        {
          "location": "spine-063-block-02005",
          "start": 156962,
          "end": 156997
        },
        {
          "location": "spine-063-block-02013",
          "start": 157902,
          "end": 157924
        }
      ],
      "knowledgeCardSha256": "9ac743191842c9e1b33bc203a7f659dcd05863067ed72ef090f5711050d5aada"
    }
  },
  {
    "number": 55,
    "title": "采补之关键是取其精华",
    "summary": "从可持续性、买卖不对等及大资金建仓的讨论，识别参与方式为何受规模和退出需要影响。",
    "boundary": "强势重复次数和股性动机未量化，性别修辞与整理后加图不提供计算依据。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-055",
      "heading": "教你炒股票55 采补之关键是取其精华 （2007-05-28 08:12:41）",
      "textRange": [
        161642,
        163647
      ],
      "authorEvidence": [
        {
          "location": "spine-064-block-02059",
          "start": 161881,
          "end": 161892
        },
        {
          "location": "spine-064-block-02060",
          "start": 162010,
          "end": 162031
        }
      ],
      "knowledgeCardSha256": "0e438a2b5b7d9bbc0355bf5d53150022ef09380c75409a07456c4d22cd507a3d"
    }
  },
  {
    "number": 56,
    "title": "5·30印花税当日行情分解",
    "summary": "突发消息案例强调已知卖点与实际可成交不同；按新前缀核对缺口、第一次反弹和柱面积范围。",
    "boundary": "历史制度与一分以下结构不能冒充本产品现有数据或当前规则。",
    "topics": [
      "replay",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-056",
      "heading": "教你炒股票56 5·30印花税当日行情分解 （2007-05-30 22:49:10）",
      "textRange": [
        163647,
        165852
      ],
      "authorEvidence": [
        {
          "location": "spine-065-block-02085",
          "start": 163958,
          "end": 163976
        },
        {
          "location": "spine-065-block-02094",
          "start": 164823,
          "end": 164841
        }
      ],
      "knowledgeCardSha256": "097a3dc6c1225d650b3500a085bfffe68d2946d93c1734e419d22ec61d640e36"
    }
  },
  {
    "number": 57,
    "title": "当下图解分析再示范——图解分析示范（二）",
    "summary": "在早期连图示范中检查全图统一精度、具体中枢和实际离开回试，再观察怎样重组成更高层。",
    "boundary": "微弱转折尚未严格量化，不能把67讲以前的线段说法直接替代后期标准。",
    "topics": [
      "segment",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-057",
      "heading": "教你炒股票57 当下图解分析再示范——图解分析示范（二） （2007-05-31 22:35:44）",
      "textRange": [
        165852,
        168791
      ],
      "authorEvidence": [
        {
          "location": "spine-066-block-02125",
          "start": 167452,
          "end": 167493
        },
        {
          "location": "spine-066-block-02125",
          "start": 167565,
          "end": 167591
        }
      ],
      "knowledgeCardSha256": "47660492420e80c3f0758a36d3e0cacda5b5e5d2b1c1bd3f610827cf523ee725"
    }
  },
  {
    "number": 58,
    "title": "图解分析示范（三）",
    "summary": "辨认强下段、末端形成与真正完成的不同，第三类点始终针对最近的相应中枢。",
    "boundary": "进入背驰段可能被后续加速取消，近似压力数值不能替代精确中枢边界。",
    "topics": [
      "segment",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-058",
      "heading": "教你炒股票58 图解分析示范（三） （2007-06-04 22:34:47）",
      "textRange": [
        168791,
        170764
      ],
      "authorEvidence": [
        {
          "location": "spine-067-block-02145",
          "start": 169426,
          "end": 169464
        },
        {
          "location": "spine-067-block-02150",
          "start": 169867,
          "end": 169908
        }
      ],
      "knowledgeCardSha256": "1ebd9ec004b88f689856efa1c16221528387660ea5e7c21e482785d9397d83f2"
    }
  },
  {
    "number": 59,
    "title": "图解分析示范（四）",
    "summary": "从连续示范比较价格幅度、段数与精度选择，练习在多种合法中枢视角下保持边界一致。",
    "boundary": "统一精度应事前决定；尚未走完的图不能宣告线段或整体走势结束。",
    "topics": [
      "segment",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-059",
      "heading": "教你炒股票59 图解分析示范（四） （2007-06-14 08:23:43）",
      "textRange": [
        170764,
        172909
      ],
      "authorEvidence": [
        {
          "location": "spine-068-block-02163",
          "start": 170905,
          "end": 170922
        },
        {
          "location": "spine-068-block-02164",
          "start": 170979,
          "end": 170993
        }
      ],
      "knowledgeCardSha256": "196c69b785fa8dc3e8684aa351029882a338cf8b8b8010b173a3d477d08d8493"
    }
  },
  {
    "number": 60,
    "title": "图解分析示范（五）",
    "summary": "用已完成低层结构检查新中枢与换挡机会，比较不同操作级别怎样响应同一小级变化。",
    "boundary": "心理合力不是可由图唯一识别的机制；消息可使理论点位无法成交。",
    "topics": [
      "timeframe",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-060",
      "heading": "教你炒股票60 图解分析示范（五） （2007-06-19 08:04:06）",
      "textRange": [
        172909,
        176380
      ],
      "authorEvidence": [
        {
          "location": "spine-069-block-02194",
          "start": 173042,
          "end": 173080
        },
        {
          "location": "spine-069-block-02213",
          "start": 174888,
          "end": 174915
        }
      ],
      "knowledgeCardSha256": "50c608273a45c1303c61a014a25fd45949dfc8047ef5e17d271f85336180e957"
    }
  },
  {
    "number": 61,
    "title": "区间套定位标准图解——图解分析示范（六）",
    "summary": "沿外层末段逐级查看真实内部比较，先提出候选，再用新增力度否证或继续定位。",
    "boundary": "后来的最高价不能当触发时刻；三类点须明确前三成枢、离开和首次回试。",
    "topics": [
      "timeframe",
      "divergence",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-061",
      "heading": "教你炒股票61 区间套定位标准图解——图解分析示范（六） （2007-06-21 08:13:21）",
      "textRange": [
        176380,
        179135
      ],
      "authorEvidence": [
        {
          "location": "spine-070-block-02238",
          "start": 177288,
          "end": 177310
        },
        {
          "location": "spine-070-block-02239",
          "start": 177322,
          "end": 177358
        }
      ],
      "knowledgeCardSha256": "f3edd69a029d0b8fca23dcae65c90af1120b5a4224bd7858a576376d8b851b64"
    }
  },
  {
    "number": 62,
    "title": "分型、笔与线段",
    "summary": "从包含后的三K分型连接有效顶底，区分分型共K、分型间隔及线段的必要组成。",
    "boundary": "本讲旧笔标准与编者所谓新笔不可混用；三笔本身不充分确认线段。",
    "topics": [
      "inclusion",
      "fractal",
      "stroke"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-062",
      "heading": "教你炒股票62 分型、笔与线段 （2007-06-30 09:49:51）",
      "textRange": [
        179135,
        180766
      ],
      "authorEvidence": [
        {
          "location": "spine-071-block-02264",
          "start": 179389,
          "end": 179427
        },
        {
          "location": "spine-071-block-02266",
          "start": 179636,
          "end": 179650
        }
      ],
      "knowledgeCardSha256": "df8ce733d9e00012760629e27090729ef7b29297c4632d0974383fa1ef56d057"
    }
  },
  {
    "number": 63,
    "title": "基本概念再梳理",
    "summary": "把K线图当观察显微镜，区分中枢的递归层级、在更大图上记忆构造和选指标窗口。",
    "boundary": "周期和级别无一一映射，跨图调参数的方便不证明严格等价。",
    "topics": [
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-063",
      "heading": "教你炒股票63 基本概念再梳理 （2007-07-02 00:07:39）",
      "textRange": [
        180766,
        183272
      ],
      "authorEvidence": [
        {
          "location": "spine-072-block-02287",
          "start": 181301,
          "end": 181323
        },
        {
          "location": "spine-072-block-02288",
          "start": 181493,
          "end": 181523
        }
      ],
      "knowledgeCardSha256": "0ed14390c64924cc6c567c1b833bf6057f3e25e4e304c5a4720d630ad99bf6bb"
    }
  },
  {
    "number": 64,
    "title": "去机场路上给各位补补课",
    "summary": "用连续图检查统一精度、单笔破坏与正确力度参照，区分线段以下类结构和正式中枢。",
    "boundary": "本讲处于特征序列定义以前，类二卖和单笔破坏不能直接判段完成。",
    "topics": [
      "segment",
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-064",
      "heading": "教你炒股票64 去机场路上给各位补补课 （2007-07-02 21:37:44）",
      "textRange": [
        183272,
        185540
      ],
      "authorEvidence": [
        {
          "location": "spine-073-block-02315",
          "start": 183805,
          "end": 183839
        },
        {
          "location": "spine-073-block-02319",
          "start": 184250,
          "end": 184281
        }
      ],
      "knowledgeCardSha256": "7f9a6b908a761c2c0ca986a294c2653f230393dff2ecdb237d2fc244f7761106"
    }
  },
  {
    "number": 65,
    "title": "再说分型，笔和线段",
    "summary": "逐对处理包含并保留方向和原始映射，再核对有效顶底交替、笔破坏及前三笔重叠。",
    "boundary": "起始全包含或全等缺少前驱时保留待核；笔破坏不等于线段结束。",
    "topics": [
      "inclusion",
      "stroke",
      "segment"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-065",
      "heading": "教你炒股票65 再说分型，笔和线段 （2007-07-16 22:14:16）",
      "textRange": [
        185540,
        188889
      ],
      "authorEvidence": [
        {
          "location": "spine-074-block-02339",
          "start": 185992,
          "end": 186003
        },
        {
          "location": "spine-074-block-02339",
          "start": 186083,
          "end": 186121
        }
      ],
      "knowledgeCardSha256": "6ac2510596bb447b35907bdd11a8ace6861cc68c7641a802fa7eb2900079b7d4"
    }
  },
  {
    "number": 66,
    "title": "主力资金的食物链",
    "summary": "把图形合力与关于资金生态的战略叙事分开，避免只凭K线推断唯一主力身份。",
    "boundary": "大资金食物链是作者解释模型，编者基本面决定方向的扩展不是已证因果。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-066",
      "heading": "教你炒股票66 主力资金的食物链 （2007-07-30 22:42:05）",
      "textRange": [
        188889,
        190532
      ],
      "authorEvidence": [
        {
          "location": "spine-075-block-02390",
          "start": 189311,
          "end": 189326
        },
        {
          "location": "spine-075-block-02391",
          "start": 189395,
          "end": 189422
        }
      ],
      "knowledgeCardSha256": "36d42c738969e556af32d848972b4ce3c8b6c83c79df95d8ce18d476ab0e9001"
    }
  },
  {
    "number": 67,
    "title": "线段划分的标准",
    "summary": "按段方向建立逆向特征序列，标准化后分别核对无特征缺口与有缺口的完成情形。",
    "boundary": "特征缺口不同于K线跳空，单笔越界不足；包含归属还须对照71和78讲。",
    "topics": [
      "segment"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-067",
      "heading": "教你炒股票67 线段划分的标准 （2007-08-01 22:31:55）",
      "textRange": [
        190532,
        192382
      ],
      "authorEvidence": [
        {
          "location": "spine-076-block-02408",
          "start": 190878,
          "end": 190912
        },
        {
          "location": "spine-076-block-02408",
          "start": 190948,
          "end": 190976
        }
      ],
      "knowledgeCardSha256": "54a184c2586776e202a605729f18298b4cd63167f3ca18e0b13d3ae845452413"
    }
  },
  {
    "number": 68,
    "title": "走势预测的精确意义",
    "summary": "把预测理解为完整分类、边界和响应，练习列出当前尚未触发的其他分支。",
    "boundary": "物理类比和概率修辞不构成证明；预案不能把负效用写成负价格。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-068",
      "heading": "教你炒股票68 走势预测的精确意义 （2007-08-05 10:36:28）",
      "textRange": [
        192382,
        195804
      ],
      "authorEvidence": [
        {
          "location": "spine-077-block-02440",
          "start": 193591,
          "end": 193630
        },
        {
          "location": "spine-077-block-02446",
          "start": 194114,
          "end": 194125
        }
      ],
      "knowledgeCardSha256": "3023fd52ec959fc128c5637f7363b2981cef55b8ecb3961826f3faf161a38d8f"
    }
  },
  {
    "number": 69,
    "title": "月线分段与上海大势分析、预判",
    "summary": "在月线粗观察中使用相同分型与笔规则，区分未完成图的取舍和已经完成历史的证据。",
    "boundary": "当时月线预判不是后来收益认证，编者作业解不能倒灌成正文定义。",
    "topics": [
      "fractal",
      "stroke",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-069",
      "heading": "教你炒股票69 月线分段与上海大势分析、预判 （2007-08-09 23:03:22）",
      "textRange": [
        195804,
        197837
      ],
      "authorEvidence": [
        {
          "location": "spine-078-block-02472",
          "start": 196474,
          "end": 196505
        },
        {
          "location": "spine-078-block-02466",
          "start": 196012,
          "end": 196026
        }
      ],
      "knowledgeCardSha256": "56f94bbdfd6a6ec2f1f44267c68816ea6dc35b0a6fd1e7dcc41f7834dd57bf25"
    }
  },
  {
    "number": 70,
    "title": "一个教科书式走势的示范分析",
    "summary": "对同一示范分别按不同级别观察，同时核对段的时间结束、实际极值和上层区间表达。",
    "boundary": "上层把部件区间标准化到极值，不表示早先极值时刻已确认结束。",
    "topics": [
      "segment",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-070",
      "heading": "教你炒股票70 一个教科书式走势的示范分析 （2007-08-15 22:41:35）",
      "textRange": [
        197837,
        199899
      ],
      "authorEvidence": [
        {
          "location": "spine-079-block-02500",
          "start": 198465,
          "end": 198484
        },
        {
          "location": "spine-079-block-02508",
          "start": 199089,
          "end": 199111
        }
      ],
      "knowledgeCardSha256": "f6b79552c824e65814eb2f6492b4d99b70fe6e264e7cc492d7c3e69b246af366"
    }
  },
  {
    "number": 71,
    "title": "线段划分标准的再分辨",
    "summary": "围绕候选分界检查特征元素到底属于哪一序列，避免跨不同性质的序列任意包含合并。",
    "boundary": "假设边界两侧的禁合并与第二序列标准化不能混用，须连同78讲核对。",
    "topics": [
      "segment"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-071",
      "heading": "教你炒股票71 线段划分标准的再分辨 （2007-08-16 23:02:06）",
      "textRange": [
        199899,
        202454
      ],
      "authorEvidence": [
        {
          "location": "spine-080-block-02522",
          "start": 200003,
          "end": 200032
        },
        {
          "location": "spine-080-block-02525",
          "start": 200397,
          "end": 200425
        }
      ],
      "knowledgeCardSha256": "669cabec9c08c416d8b6a18e7503e5a5f4a2a00ac7b7740d6dc48b8f7b5b7084"
    }
  },
  {
    "number": 72,
    "title": "本ID已有课程的再梳理",
    "summary": "回看课程演进：均线是入门，形态与动力各有作用，线段早期不严密说明须被后期标准限定。",
    "boundary": "自我宣称完备不等于独立认证；不能从前课抽一句话覆盖67讲后的规则。",
    "topics": [
      "segment",
      "divergence",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-072",
      "heading": "教你炒股票72 本ID已有课程的再梳理 （2007-08-21 22:37:20）",
      "textRange": [
        202454,
        206962
      ],
      "authorEvidence": [
        {
          "location": "spine-081-block-02558",
          "start": 203093,
          "end": 203107
        },
        {
          "location": "spine-081-block-02566",
          "start": 204135,
          "end": 204145
        }
      ],
      "knowledgeCardSha256": "0c6e9b6534f23b9c7c81cd5c75f11d885e80bd8a2e8a24a35e733ea25d27f479"
    }
  },
  {
    "number": 73,
    "title": "市场获利机会的绝对分类",
    "summary": "区分中枢上移与中枢震荡两类机会，并将所选级别放到更大结构与自己的时间资源中。",
    "boundary": "行业配置比例是历史示例，结构机会不自动给出收益或资金分配答案。",
    "topics": [
      "center",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-073",
      "heading": "教你炒股票73 市场获利机会的绝对分类 （2007-08-23 22:35:20）",
      "textRange": [
        206962,
        209828
      ],
      "authorEvidence": [
        {
          "location": "spine-082-block-02600",
          "start": 207078,
          "end": 207104
        },
        {
          "location": "spine-082-block-02619",
          "start": 208850,
          "end": 208906
        }
      ],
      "knowledgeCardSha256": "60c8f06186e1cf587eb717050f027a8ac8d1d7bc3c9c79a4148b5e0b03d4d40e"
    }
  },
  {
    "number": 74,
    "title": "如何躲避政策性风险",
    "summary": "把无法预知的政策事件转成事前应对问题：资金期限、承受范围、退出机会与资源是否足够。",
    "boundary": "作者当时的政策影响判断不是无条件规律；零成本仍有市场和执行风险。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-074",
      "heading": "教你炒股票74 如何躲避政策性风险 （2007-08-28 08:41:11）",
      "textRange": [
        209828,
        212405
      ],
      "authorEvidence": [
        {
          "location": "spine-083-block-02634",
          "start": 209869,
          "end": 209896
        },
        {
          "location": "spine-083-block-02647",
          "start": 211389,
          "end": 211424
        }
      ],
      "knowledgeCardSha256": "54d377b72d30cef0291339162f6e5a9cd1a67ff9e39f0cbc1239b62579d178ac"
    }
  },
  {
    "number": 75,
    "title": "逗庄家玩的一些杂史（一）",
    "summary": "从匿名大资金轶事辨认长期资源、资金脆弱性和幸存者叙事，关注哪些部分没有交易账支持。",
    "boundary": "极端回撤后成功的故事不能证明死扛有效，也不进行匿名对象反向识别。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-075",
      "heading": "教你炒股票75 逗庄家玩的一些杂史（一） （2007-08-29 22:00:23）",
      "textRange": [
        212405,
        215261
      ],
      "authorEvidence": [
        {
          "location": "spine-084-block-02661",
          "start": 212449,
          "end": 212476
        },
        {
          "location": "spine-084-block-02662",
          "start": 212509,
          "end": 212542
        }
      ],
      "knowledgeCardSha256": "6b749b65d5a5fd269df9b4adabc3bedbaedc9b7b6427658ff5472ad769f0d0a3"
    }
  },
  {
    "number": 76,
    "title": "逗庄家玩的一些杂史（二）",
    "summary": "将时间、空间和资金期限的博弈故事作为约束提示，检查资源差异为何改变执行结果。",
    "boundary": "轶事比例不是普适成功率，不把误导、施压或盘口干预提炼为功能。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-076",
      "heading": "教你炒股票76 逗庄家玩的一些杂史（二） （2007-09-03 19:19:43）",
      "textRange": [
        215261,
        217403
      ],
      "authorEvidence": [
        {
          "location": "spine-085-block-02689",
          "start": 215361,
          "end": 215388
        },
        {
          "location": "spine-085-block-02692",
          "start": 215487,
          "end": 215520
        }
      ],
      "knowledgeCardSha256": "674f542ff2d49187b7596510a7846cb0d7ca8414b156fd527ac264c3249736e7"
    }
  },
  {
    "number": 77,
    "title": "一些概念的再分辨",
    "summary": "区分K线缺口与特征缺口，记录有限时点的回补阶段，再检查分型取舍与线段完成条件。",
    "boundary": "有限观察不能证明永不回补；单笔破坏和一般唯一性论述不替代完整确认。",
    "topics": [
      "fractal",
      "stroke",
      "segment"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-077",
      "heading": "教你炒股票77 一些概念的再分辨 （2007-09-05 23:24:01）",
      "textRange": [
        217403,
        221928
      ],
      "authorEvidence": [
        {
          "location": "spine-086-block-02713",
          "start": 217662,
          "end": 217695
        },
        {
          "location": "spine-086-block-02742",
          "start": 219796,
          "end": 219818
        }
      ],
      "knowledgeCardSha256": "33c7cffb7b01b4b8983d8afb0b9da1192b817ba349a6db7328a4da468d7bfb77"
    }
  },
  {
    "number": 78,
    "title": "继续说线段的划分",
    "summary": "追踪古怪线段为何延续，第二情形的反向序列仍须标准化，部件区间与原端点时刻分别保存。",
    "boundary": "不能为了得到常见外观强拆线段；区间标准化不提供更早的历史可见性。",
    "topics": [
      "segment"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-078",
      "heading": "教你炒股票78 继续说线段的划分 （2007-09-06 22:28:31）",
      "textRange": [
        221928,
        224555
      ],
      "authorEvidence": [
        {
          "location": "spine-087-block-02782",
          "start": 223367,
          "end": 223387
        },
        {
          "location": "spine-087-block-02786",
          "start": 223601,
          "end": 223634
        }
      ],
      "knowledgeCardSha256": "0a8557de3ac7b104a338938bac0b34ad68796138e0c8842b7a6a8f1b66ca91d5"
    }
  },
  {
    "number": 79,
    "title": "分型的辅助操作与问题再解答",
    "summary": "按时间、资金与反应能力选择观察尺度，并将日周分型的辅助意义与内部结构核验分开。",
    "boundary": "分型未必成笔，MA5仅辅助；不同规模的叙事不构成统一投资建议。",
    "topics": [
      "fractal",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-079",
      "heading": "教你炒股票79 分型的辅助操作与问题再解答 （2007-09-10 22:37:13）",
      "textRange": [
        224555,
        229771
      ],
      "authorEvidence": [
        {
          "location": "spine-088-block-02829",
          "start": 226959,
          "end": 226987
        },
        {
          "location": "spine-088-block-02834",
          "start": 227356,
          "end": 227381
        }
      ],
      "knowledgeCardSha256": "4a3b7ea875c90e4026f938dc4af4548a021a5d8ed6a598ea02da2494a9b411d7"
    }
  },
  {
    "number": 80,
    "title": "市场不相信眼泪",
    "summary": "在顶分型、成笔与中继的不同分支中复盘情绪和节奏，记下判断与实际证据的差别。",
    "boundary": "所有顶有顶分型不能反推每个顶分型都是最终顶部；修辞概率没有样本。",
    "topics": [
      "fractal",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-080",
      "heading": "教你炒股票80 市场不相信眼泪 （2007-09-11 21:38:07）",
      "textRange": [
        229771,
        232803
      ],
      "authorEvidence": [
        {
          "location": "spine-089-block-02882",
          "start": 230241,
          "end": 230252
        },
        {
          "location": "spine-089-block-02883",
          "start": 230369,
          "end": 230402
        }
      ],
      "knowledgeCardSha256": "4a1a7afceaf1137d8a35949922f4b3fc7c98ed69ca5e6fd2827033b7fa1859fa"
    }
  },
  {
    "number": 81,
    "title": "分型，走势类型的哲学本质",
    "summary": "理解分型与走势类型的跨尺度相似关系，观察不同级别的状态如何同时成立。",
    "boundary": "后84讲修订自相似用语；不存在分型是限制条件，有分型却未必完成顶底。",
    "topics": [
      "fractal",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-081",
      "heading": "教你炒股票81 分型，走势类型的哲学本质 （2007-09-17 22:57:16）",
      "textRange": [
        232803,
        234639
      ],
      "authorEvidence": [
        {
          "location": "spine-090-block-02923",
          "start": 233200,
          "end": 233223
        },
        {
          "location": "spine-090-block-02929",
          "start": 233885,
          "end": 233905
        }
      ],
      "knowledgeCardSha256": "bcd1dc9e653d9bbc11f036dbb57130c894870ba59667e9a86a0d6e8bdac62949"
    }
  },
  {
    "number": 82,
    "title": "分型结构的心理因素",
    "summary": "阅读三根K线的心理解释，再将分型后成笔或中继放回相应内部走势中核对。",
    "boundary": "OHLC不能证明心理因果；强弱措辞与三类点方向的源内疑点保留。",
    "topics": [
      "fractal",
      "stroke"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-082",
      "heading": "教你炒股票82 分型结构的心理因素 （2007-09-24 21:31:06）",
      "textRange": [
        234639,
        237632
      ],
      "authorEvidence": [
        {
          "location": "spine-091-block-02945",
          "start": 235045,
          "end": 235071
        },
        {
          "location": "spine-091-block-02962",
          "start": 236562,
          "end": 236587
        }
      ],
      "knowledgeCardSha256": "a691a2f3049bf4be8babd3f4c5f173e76da97d288fb06a533d19e44e899f1446"
    }
  },
  {
    "number": 83,
    "title": "笔－线段与线段－最小中枢结构的不同心理意义",
    "summary": "比较以笔和以线段作为最低构件的稳定性理由，理解确认反复为什么比单次波动更充分。",
    "boundary": "编者日周笔构件建议与正文最低层方案不同，不据数量措辞疑点另造规则。",
    "topics": [
      "stroke",
      "segment",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-083",
      "heading": "教你炒股票83 笔－线段与线段－最小中枢结构的不同心理意义 （2007-09-26 21:28:05）",
      "textRange": [
        237632,
        239493
      ],
      "authorEvidence": [
        {
          "location": "spine-092-block-02976",
          "start": 237740,
          "end": 237775
        },
        {
          "location": "spine-092-block-02979",
          "start": 238150,
          "end": 238175
        }
      ],
      "knowledgeCardSha256": "03d75dbdd596c4d97c7ab80b0346d42c0ffc1a7e301a7f8939354b8112492a90"
    }
  },
  {
    "number": 84,
    "title": "学习本ID理论必须注意的一些问题",
    "summary": "区分最低层种子和高层递归规则，认识术语修订以及结构级别与时间长短没有绝对对应。",
    "boundary": "允许研究其他种子不代表本引擎可任意换规则；理论优越性仍需独立证据。",
    "topics": [
      "timeframe",
      "segment"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-084",
      "heading": "教你炒股票84 学习本ID理论必须注意的一些问题 （2007-10-07 16:09:06）",
      "textRange": [
        239493,
        243151
      ],
      "authorEvidence": [
        {
          "location": "spine-093-block-02996",
          "start": 239784,
          "end": 239799
        },
        {
          "location": "spine-093-block-03014",
          "start": 241919,
          "end": 241958
        }
      ],
      "knowledgeCardSha256": "976ccd65f2c6e2f87ece45ed55b9fc99d676317bef572ec131c2a5c1853818e1"
    }
  },
  {
    "number": 85,
    "title": "逗庄家玩的一些杂史（三）",
    "summary": "从匿名顶部故事中区分资金自述、后见动机解释与图上可核对的级别变化。",
    "boundary": "作者自称合规与收益均未认证，不复刻筹码转移、误导传播等操作。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-085",
      "heading": "教你炒股票85 逗庄家玩的一些杂史（三） （2007-10-22 21:42:06）",
      "textRange": [
        243151,
        245619
      ],
      "authorEvidence": [
        {
          "location": "spine-094-block-03031",
          "start": 243420,
          "end": 243444
        },
        {
          "location": "spine-094-block-03030",
          "start": 243215,
          "end": 243246
        }
      ],
      "knowledgeCardSha256": "2f55f03956680ba9e494c874d725aa359d9077916773cc8ace4952996066d979"
    }
  },
  {
    "number": 86,
    "title": "走势分析必须杜绝一根筋思维",
    "summary": "同一个小级点要结合大结构的位置和方向解释，区分旧中枢三类点与新转折语境。",
    "boundary": "小点被破不自动否定大点；本讲保守二买程序不覆盖101讲完整分类。",
    "topics": [
      "signals",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-086",
      "heading": "教你炒股票86 走势分析必须杜绝一根筋思维 （2007-10-24 21:53:45）",
      "textRange": [
        245619,
        249365
      ],
      "authorEvidence": [
        {
          "location": "spine-095-block-03062",
          "start": 246155,
          "end": 246183
        },
        {
          "location": "spine-095-block-03071",
          "start": 247025,
          "end": 247053
        }
      ],
      "knowledgeCardSha256": "3755722bacd507609363d013191c48eadf0193d0482f5aec8b6819eb792719b6"
    }
  },
  {
    "number": 87,
    "title": "逗庄家玩的一些杂史（四）",
    "summary": "区分账面市值、实际投入和现金回收，并观察匿名做底故事中的资金及信息不对称。",
    "boundary": "整理图实名不等于作者认证对象，负成本和操控能力均不证明无风险。",
    "topics": [],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-087",
      "heading": "教你炒股票87 逗庄家玩的一些杂史（四） （2007-10-30 22:05:40）",
      "textRange": [
        249365,
        251526
      ],
      "authorEvidence": [
        {
          "location": "spine-096-block-03111",
          "start": 249440,
          "end": 249483
        },
        {
          "location": "spine-096-block-03117",
          "start": 250103,
          "end": 250148
        }
      ],
      "knowledgeCardSha256": "46430d1ee3984bd473dc0e2321d4e60a2ac1fca4eb7152ce59621cd6afbe948e"
    }
  },
  {
    "number": 88,
    "title": "图形生长的一个具体案例",
    "summary": "走势结束到新类型明确之间保留中阴阶段，继续借旧中枢核对震荡，并给每个点附参考层次。",
    "boundary": "中阴不等于新完整走势必为盘整，编者的简化定义不能删掉原分支。",
    "topics": [
      "center",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-088",
      "heading": "教你炒股票88 图形生长的一个具体案例 （2007-11-06 22:38:43）",
      "textRange": [
        251526,
        254615
      ],
      "authorEvidence": [
        {
          "location": "spine-097-block-03140",
          "start": 251837,
          "end": 251872
        },
        {
          "location": "spine-097-block-03145",
          "start": 252328,
          "end": 252353
        }
      ],
      "knowledgeCardSha256": "0bb3dd9afe0b003192368eb90fd8273e038e0f4a8124d38d7839d275e08cf558"
    }
  },
  {
    "number": 89,
    "title": "中阴阶段具体分析",
    "summary": "区分中枢这个构件与盘整这个完整类型，按实际延伸或三类点逐步观察新结构。",
    "boundary": "原文绝对准确及必然升级说法未给独立证明，不能以幅度小定义盘整。",
    "topics": [
      "center",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-089",
      "heading": "教你炒股票89 中阴阶段具体分析 （2007-11-18 20:14:06）",
      "textRange": [
        254615,
        256968
      ],
      "authorEvidence": [
        {
          "location": "spine-098-block-03182",
          "start": 255532,
          "end": 255561
        },
        {
          "location": "spine-098-block-03187",
          "start": 256009,
          "end": 256055
        }
      ],
      "knowledgeCardSha256": "74f0f5f6aca4960b2398a0b435b1ea231a5714cd185865888548fda182daaf34"
    }
  },
  {
    "number": 90,
    "title": "中阴阶段结束时间的辅助判断",
    "summary": "BOLL用于观察轨道超强区、失去强势与收口等辅助现象，再回到结构确认。",
    "boundary": "没有完整统一参数与成功率证据，收口不保证结束方向或精确时间。",
    "topics": [
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-090",
      "heading": "教你炒股票90 中阴阶段结束时间的辅助判断 （2007-12-03 22:33:08）",
      "textRange": [
        256968,
        259047
      ],
      "authorEvidence": [
        {
          "location": "spine-099-block-03201",
          "start": 257013,
          "end": 257043
        },
        {
          "location": "spine-099-block-03204",
          "start": 257466,
          "end": 257494
        }
      ],
      "knowledgeCardSha256": "1d280ecd4e107126c315613afe03229c58fb3605f67714b6f4bf5371cc679225"
    }
  },
  {
    "number": 91,
    "title": "走势结构的两重表里关系（一）",
    "summary": "用方向与分型构造、延伸组成四态，比较小周期警告是否持续并真正影响大周期。",
    "boundary": "图中的第二分量负值与正文定义冲突；自动赚钱设想不是可验证算法承诺。",
    "topics": [
      "fractal",
      "stroke",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-091",
      "heading": "教你炒股票91 走势结构的两重表里关系（一） （2007-12-17 21:40:15）",
      "textRange": [
        259047,
        262314
      ],
      "authorEvidence": [
        {
          "location": "spine-100-block-03238",
          "start": 259946,
          "end": 259983
        },
        {
          "location": "spine-100-block-03240",
          "start": 260186,
          "end": 260242
        }
      ],
      "knowledgeCardSha256": "a202763ae69353b59c3a1ba5b9f1b90bf7c27fe152adfa049f820a59340fa413"
    }
  },
  {
    "number": 92,
    "title": "中枢震荡的监视器",
    "summary": "把既定中枢中点和每段震荡中点放在同一参照中看强弱，分开越界提示与第三类点条件。",
    "boundary": "一次或多次越界均非充分条件，图文A/B方向冲突不能静默修正。",
    "topics": [
      "center",
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-092",
      "heading": "教你炒股票92 中枢震荡的监视器 （2007-12-27 20:31:33）",
      "textRange": [
        262314,
        263733
      ],
      "authorEvidence": [
        {
          "location": "spine-101-block-03266",
          "start": 262466,
          "end": 262515
        },
        {
          "location": "spine-101-block-03272",
          "start": 262838,
          "end": 262866
        }
      ],
      "knowledgeCardSha256": "5c010e881a3acb1c1c4b3ba164a266184c40a52406f3615e6b5d95e8f8fdf177"
    }
  },
  {
    "number": 93,
    "title": "走势结构的两重表里关系（二）",
    "summary": "同一分型构造态可继续或转向，结合内部走势与能力分别列出响应，再比较前后两段力度。",
    "boundary": "有效跌破、力度和数量未全部形式化，四态不能直接变成自动盈利程序。",
    "topics": [
      "fractal",
      "divergence",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-093",
      "heading": "教你炒股票93 走势结构的两重表里关系（二） （2008-01-15 18:08:05）",
      "textRange": [
        263733,
        265214
      ],
      "authorEvidence": [
        {
          "location": "spine-102-block-03285",
          "start": 263845,
          "end": 263879
        },
        {
          "location": "spine-102-block-03287",
          "start": 264069,
          "end": 264104
        }
      ],
      "knowledgeCardSha256": "fb0ee856209ad7fa249025e42a488f5179a82bcea66651917b08b98c69314544"
    }
  },
  {
    "number": 94,
    "title": "当机立断",
    "summary": "当机立断来自提前分类和可执行的退出准备。先列不利分支，再决定是否有能力参与。",
    "boundary": "完整配图含后来数据；历史T+1、通道和交易费用不因结构成立而消失。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-094",
      "heading": "教你炒股票94 当机立断 （2008-01-21 17:29:47）",
      "textRange": [
        265214,
        267097
      ],
      "authorEvidence": [
        {
          "location": "spine-103-block-03304",
          "start": 265292,
          "end": 265317
        },
        {
          "location": "spine-103-block-03315",
          "start": 266042,
          "end": 266061
        }
      ],
      "knowledgeCardSha256": "218fe1e483f26753e7ae7e091194140073742f41f47d963f41a13defb2ce2710"
    }
  },
  {
    "number": 95,
    "title": "修炼自己",
    "summary": "将个人资金管理与能力学习分开，检查是否在尚未理解亏损原因时不断追加资金。",
    "boundary": "借款打新是个人轶事；复利算例没有成功概率，也不提供现实借贷许可。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-095",
      "heading": "教你炒股票95 修炼自己 （2008-01-22 16:10:20）",
      "textRange": [
        267097,
        268546
      ],
      "authorEvidence": [
        {
          "location": "spine-104-block-03335",
          "start": 267582,
          "end": 267599
        },
        {
          "location": "spine-104-block-03336",
          "start": 267679,
          "end": 267711
        }
      ],
      "knowledgeCardSha256": "5b6eb33b4034a881529b64ee9d8724bedb9ae11c0073d543c43448440cb24748"
    }
  },
  {
    "number": 96,
    "title": "无处不在的赌徒心理",
    "summary": "复盘回本目标、怕踏空和生活支出压力如何遮住实际走势，并为自己设置学习资金边界。",
    "boundary": "纪律性的劝诫不保证长期成功，替代产品的例举不是当前推荐。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-096",
      "heading": "教你炒股票96 无处不在的赌徒心理 （2008-01-23 16:18:38）",
      "textRange": [
        268546,
        270081
      ],
      "authorEvidence": [
        {
          "location": "spine-105-block-03356",
          "start": 268768,
          "end": 268810
        },
        {
          "location": "spine-105-block-03368",
          "start": 269618,
          "end": 269635
        }
      ],
      "knowledgeCardSha256": "78dbd3f6d6a1b13a9ad43fd1cd5bc7c5ab224c60684ba77be40aacb7617ef58b"
    }
  },
  {
    "number": 97,
    "title": "中医、兵法、诗歌、操作（一）",
    "summary": "将掌握分类、当下识别和因人形成方案分成三个层次，检视会解释是否真的转成了行动能力。",
    "boundary": "医学与兵法只作类比；熟练者偏离点位的自述不是普通人放宽条件的授权。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-097",
      "heading": "教你炒股票97 中医、兵法、诗歌、操作（一） （2008-01-29 15:49:06）",
      "textRange": [
        270081,
        272186
      ],
      "authorEvidence": [
        {
          "location": "spine-106-block-03380",
          "start": 270224,
          "end": 270248
        },
        {
          "location": "spine-106-block-03385",
          "start": 270632,
          "end": 270665
        }
      ],
      "knowledgeCardSha256": "96e07d838a943f754c6d3f673e9fd5f9e4921dbb5a10117e31278085c31da8e0"
    }
  },
  {
    "number": 98,
    "title": "中医、兵法、诗歌、操作（二）",
    "summary": "围绕当前已确认段的破坏与否持续问问题，保留反弹继续和回试两侧分支。",
    "boundary": "正文编号存在疑点，不能擅改；历史交易约束与相对强势不保证有退出窗口。",
    "topics": [
      "segment",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-098",
      "heading": "教你炒股票98 中医、兵法、诗歌、操作（二） （2008-02-04 19:51:49）",
      "textRange": [
        272186,
        274380
      ],
      "authorEvidence": [
        {
          "location": "spine-107-block-03408",
          "start": 272399,
          "end": 272414
        },
        {
          "location": "spine-107-block-03415",
          "start": 273195,
          "end": 273225
        }
      ],
      "knowledgeCardSha256": "569479da2569e89490e953b692792d764382cbf66b18b84a42cd1d1c2c1c5584"
    }
  },
  {
    "number": 99,
    "title": "走势结构的两重表里关系（三）",
    "summary": "中阴阶段的新构成可能要求重组旧分解，优先保护真实中枢成立，再依时间顺序保留合法连接。",
    "boundary": "量子类比不是形式证明；危险与强弱必须写明相对上涨还是下跌。",
    "topics": [
      "center",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-099",
      "heading": "教你炒股票99 走势结构的两重表里关系（三） （2008-02-18 16:19:16）",
      "textRange": [
        274380,
        276287
      ],
      "authorEvidence": [
        {
          "location": "spine-108-block-03437",
          "start": 275232,
          "end": 275252
        },
        {
          "location": "spine-108-block-03440",
          "start": 275380,
          "end": 275399
        }
      ],
      "knowledgeCardSha256": "6cc925f5df0461538e0de668cb00bcea81015ea5dc77adccc38442699c179e2d"
    }
  },
  {
    "number": 100,
    "title": "中医、兵法、诗歌、操作（三）",
    "summary": "把不同层次的条件联立起来，逐步观察小级反弹如何或尚未改变大级结构。",
    "boundary": "结构完整分类不等于所有分支都可交易，参与和仓位仍受资金及通道约束。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-100",
      "heading": "教你炒股票100 中医、兵法、诗歌、操作（三） （2008-02-25 16:32:23）",
      "textRange": [
        276287,
        277973
      ],
      "authorEvidence": [
        {
          "location": "spine-109-block-03457",
          "start": 276748,
          "end": 276771
        },
        {
          "location": "spine-109-block-03459",
          "start": 277073,
          "end": 277107
        }
      ],
      "knowledgeCardSha256": "c93866fc04681d04af44ba46670b29bde883c66b2d23477fc488ceee2bd490c1"
    }
  },
  {
    "number": 101,
    "title": "答疑",
    "summary": "按第一次适用反弹与回试界定严格二类点，再区分二三合一、一般及低于一买的弱情形。",
    "boundary": "不能一律要求二买高于一买，反复震荡低点也不都另算严格二买。",
    "topics": [
      "signals"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-101",
      "heading": "教你炒股票101 答疑 （2008-03-04 16:14:02）",
      "textRange": [
        277973,
        279931
      ],
      "authorEvidence": [
        {
          "location": "spine-110-block-03476",
          "start": 278094,
          "end": 278138
        },
        {
          "location": "spine-110-block-03481",
          "start": 278395,
          "end": 278432
        }
      ],
      "knowledgeCardSha256": "9677587bd9f9d1a8b7786ee70952f0398f07477d020d9217e4157d14081d9bfe"
    }
  },
  {
    "number": 102,
    "title": "再说走势必完美",
    "summary": "将递归级别看作结构系统而非固定分钟标签，检视低层变化对高层变化有哪些必要约束。",
    "boundary": "低层先变化不充分推出高层转折；编者3%容差不是正文统一阈值。",
    "topics": [
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-102",
      "heading": "教你炒股票102 再说走势必完美 （2008-03-06 16:10:18）",
      "textRange": [
        279931,
        281691
      ],
      "authorEvidence": [
        {
          "location": "spine-111-block-03511",
          "start": 280461,
          "end": 280476
        },
        {
          "location": "spine-111-block-03513",
          "start": 280728,
          "end": 280753
        }
      ],
      "knowledgeCardSha256": "6b393641c685a27c5698a7a3b2bfa0b64ec38b8c54fc181b1a355b60c913d08e"
    }
  },
  {
    "number": 103,
    "title": "学屠龙术前先学好防狼术",
    "summary": "为尚不能稳定分解结构的读者介绍固定观察图上MACD双线零轴防护思路。",
    "boundary": "柱正负不等于两线位置；零轴上不充分成买点，混合或等零情形未完整规定。",
    "topics": [
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-103",
      "heading": "教你炒股票103 学屠龙术前先学好防狼术 （2008-03-19 15:58:15）",
      "textRange": [
        281691,
        282775
      ],
      "authorEvidence": [
        {
          "location": "spine-112-block-03531",
          "start": 281976,
          "end": 282017
        },
        {
          "location": "spine-112-block-03536",
          "start": 282261,
          "end": 282299
        }
      ],
      "knowledgeCardSha256": "4a3fa4d78da5699990b885e376dd174961a8efe5b41babfa78f6b251506b2e31"
    }
  },
  {
    "number": 104,
    "title": "几何结构与能量动力结构",
    "summary": "认识几何结构与能量动力之间的作者设想，同时追问变量、映射和验证证据是否真的给出。",
    "boundary": "物理术语和类比不构成市场证明，不能据此自行补造能量指标。",
    "topics": [
      "divergence"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-104",
      "heading": "教你炒股票104 几何结构与能量动力结构 （2008-03-26 15:47:42）",
      "textRange": [
        282775,
        283499
      ],
      "authorEvidence": [
        {
          "location": "spine-113-block-03556",
          "start": 283251,
          "end": 283287
        },
        {
          "location": "spine-113-block-03556",
          "start": 283302,
          "end": 283319
        }
      ],
      "knowledgeCardSha256": "63ddd7cc5717acc730333ddeee57d73e3670f42ba538575c4eb1a827058644fe"
    }
  },
  {
    "number": 105,
    "title": "远离聪明，机械操作",
    "summary": "先把复杂图形分成可检查的关节，再按已经明确的边界执行，区分稳定习惯与猜测公式。",
    "boundary": "完全分类不自动产生利润，机械执行也不是给市场规定唯一未来。",
    "topics": [
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-105",
      "heading": "教你炒股票105 远离聪明，机械操作 （2008-04-13 21:51:14）",
      "textRange": [
        283499,
        284339
      ],
      "authorEvidence": [
        {
          "location": "spine-114-block-03563",
          "start": 283712,
          "end": 283742
        },
        {
          "location": "spine-114-block-03564",
          "start": 283776,
          "end": 283789
        }
      ],
      "knowledgeCardSha256": "c71bb97e16f7300277f692137854fa643455456bce5cfda9606bc03f01d05716"
    }
  },
  {
    "number": 106,
    "title": "均线，轮动与缠中说禅板块强弱指标",
    "summary": "按反弹历史曾攻克的均线定义类别，再理解等权板块强弱的构想与跨品种比较。",
    "boundary": "历史路径不能改成当前在线上方计数，参数和攻克确认没有完整通用合同。",
    "topics": [
      "divergence",
      "timeframe"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-106",
      "heading": "教你炒股票106 均线，轮动与缠中说禅板块强弱指标 （2008-07-10 12:12:22）",
      "textRange": [
        284339,
        286547
      ],
      "authorEvidence": [
        {
          "location": "spine-115-block-03578",
          "start": 284451,
          "end": 284467
        },
        {
          "location": "spine-115-block-03579",
          "start": 284559,
          "end": 284591
        }
      ],
      "knowledgeCardSha256": "8b3401cce17768d390539ec3594e4f67116f9dc61551dcadfe34ceb0eba1f571"
    }
  },
  {
    "number": 107,
    "title": "如何操作短线反弹",
    "summary": "反弹即使有完整结构，也可能没有足够可实现的价差。按次级分段检查过程，而不预设整个终点。",
    "boundary": "第三上段未必超过第一上段；手续费、可卖库存和通道缺一不可。",
    "topics": [
      "timeframe",
      "replay"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-107",
      "heading": "教你炒股票107 如何操作短线反弹 （2008-08-19 16:10:39）",
      "textRange": [
        286547,
        288117
      ],
      "authorEvidence": [
        {
          "location": "spine-116-block-03611",
          "start": 286933,
          "end": 286964
        },
        {
          "location": "spine-116-block-03612",
          "start": 286988,
          "end": 287032
        }
      ],
      "knowledgeCardSha256": "1d99363dfeefcc451ae87042777ce2a0099b305106183bbef85d22298abb3228"
    }
  },
  {
    "number": 108,
    "title": "何谓底部？从月线看中期走势演化",
    "summary": "分别理解走势类型底部构造与较粗的底分型区间：先出现三卖可失败，先出现三买才谈相应完成。",
    "boundary": "不能漏掉失败分支；后来配图低点不属于原发布时已知，也不能用分型底代替类型底。",
    "topics": [
      "fractal",
      "signals",
      "center"
    ],
    "source": {
      "sourceId": "chanlun-compiled-2015",
      "section": "lesson-108",
      "heading": "教你炒股票108 何谓底部？从月线看中期走势演化 （2008-08-29 09:15:01）",
      "textRange": [
        288117,
        290028
      ],
      "authorEvidence": [
        {
          "location": "spine-117-block-03627",
          "start": 288255,
          "end": 288316
        },
        {
          "location": "spine-117-block-03629",
          "start": 288457,
          "end": 288513
        }
      ],
      "knowledgeCardSha256": "f702b99824559c8ad09062f5789ef3d78a68865dcc905c0f92ab2500f943912a"
    }
  }
];
  function get(number) {
    return Number.isInteger(number) && number >= 1 && number <= 108 ? chapters[number - 1] : null;
  }
  function search(query) {
    const needle = String(query || '').trim().toLocaleLowerCase();
    if (!needle) return [...chapters];
    return chapters.filter(row => [String(row.number), '第' + row.number + '讲', row.title, row.summary, row.boundary, ...row.topics].join(' ').toLocaleLowerCase().includes(needle));
  }
  return Object.freeze({edition: Object.freeze(edition), chapters: Object.freeze(chapters.map(row => Object.freeze(row))), get, search});
});

;
/* app/chan-learning-content.js */
/* Original learning copy. References identify our declared rules, not a
   competitor's calculation or a redistribution of the source book. */
(function (root, factory) {
  'use strict';
  const value = factory();
  if (typeof module === 'object' && module.exports) module.exports = value;
  if (root) root.ChanLearningContent = value;
})(typeof window !== 'undefined' ? window : null, function () {
  'use strict';
  const sources = {
    formation: {label: '本项目：买卖点形成判断', href: 'docs/PATTERN_FORMATION.md'},
    nesting: {label: '本项目：结构嵌套与章节依据', href: 'docs/STRUCTURAL_NESTING.md'},
    force: {label: '本项目：背驰证据与测量边界', href: 'docs/DIVERGENCE_EVIDENCE.md'},
    data: {label: '本项目：数据与观察时序合同', href: 'docs/DATA_CONTRACT.md'},
    limits: {label: '本项目：计算范围与限制', href: 'docs/LIMITATIONS.md'},
    help: {label: '工作台操作帮助', href: 'docs/help.html'},
    cboe: {label: 'Cboe：VIX的含义', href: 'https://www.cboe.com/tradable_products/cboe_minis/vix_mini_vix/'},
    yield: {label: 'FRED：10年与2年美债利差', href: 'https://fred.stlouisfed.org/series/T10Y2Y'},
    financials: {label: 'SEC：阅读财务报表', href: 'https://www.sec.gov/investor/pubs/begfinstmtguide.htm'},
    pe: {label: 'Investor.gov：市盈率', href: 'https://www.investor.gov/introduction-investing/investing-basics/glossary/price-earnings-pe-ratio'},
    sp500: {label: 'S&P DJI：标普500', href: 'https://www.spglobal.com/spdji/en/indices/equity/sp-500/'},
    nasdaq: {label: 'Nasdaq：纳斯达克100', href: 'https://indexes.nasdaq.com/Index/Overview/NDX'},
    hsi: {label: '恒生指数公司：恒生指数', href: 'https://www.hsi.com.hk/en-hk/indexes/all-indexes/index-details/?seriesCode=hsi'},
    wyckoff: {label: 'Wyckoff Analytics：方法与术语', href: 'https://www.wyckoffanalytics.com/wyckoff-method/'},
    smc: {label: 'LuxAlgo：SMC术语的一种公开实现', href: 'https://www.luxalgo.com/library/indicator/smart-money-concepts-smc/'}
  };
  const topics = [
    {id: 'inclusion', title: '包含关系与K线整理', intro: '先看清输入，再看结构。', chapters: [62, 65], sources: ['data', 'limits'], caseId: 'inclusion-fractal',
      paragraphs: ['相邻K线的高低区间互相包住时，需要先按当前已确定的方向处理包含，再寻找分型。每次处理后的区间要重新与下一根比较，不能把原始K线的包含关系直接传递下去。', '图中合并后的一个区间可能来自多根原始K线。检查结构时，应能沿证据返回这些原始位置，并核对是否均已收盘。起始方向无法确定、来源不完整等情况要保留待核。'],
      checks: ['区分原始K线与整理后的K线。', '核对合并区间与其原始来源范围。', '先固定观察时点，再看右侧新增K线带来的变化。'], boundary: '这里解释阅读路径。包含方向、等值处理与起始规则由本项目版本和证据决定。'},
    {id: 'fractal', title: '顶底分型', intro: '局部拐点是观察起点。', chapters: [62, 65, 69], sources: ['data', 'limits'], caseId: 'inclusion-fractal',
      paragraphs: ['在完成包含处理后，用相邻三个区间共同判断局部顶底：顶分型的中间区间高点和低点都高于两侧，底分型则都低于两侧。只看到一个尖峰还不足以具备三根的证据。', '分型的位置与它变得可知的时间不同。回放到右侧证据尚未出现的时点，不能使用后来才完成的分型。'],
      checks: ['点选分型，查看组成区间。', '分别记录极值所在时间与依赖证据可用时间。', '向前推进一个已收盘前缀，观察待定尾部。'], boundary: '一个分型不自动构成笔，更不自动构成一二三类点。'},
    {id: 'stroke', title: '笔与端点证据', intro: '端点、间隔和完成性一起核对。', chapters: [62, 65, 69], sources: ['data', 'limits'], caseId: 'stroke-endpoints',
      paragraphs: ['笔连接符合本项目所声明规则的有效顶底分型。两个价格极值之间能画出一条线，不代表笔的间隔、组成与完成条件都满足。', '末端结构可能继续延长或被后续完成结构替代。读图时同时看线型、状态和证据，避免只靠颜色或线条粗细判断。'],
      checks: ['点选一笔，核对两个端点与原始范围。', '检查端点分型、间隔和完成证据。', '比较较早前缀与当前前缀，写下变化原因。'], boundary: '笔的完成不能替代线段或次级走势类型的完成。'},
    {id: 'segment', title: '线段与组成', intro: '把组成关系展开，检查它为何能完成。', chapters: [62, 65, 67, 71], sources: ['data', 'limits'], caseId: 'center-composition',
      paragraphs: ['线段建立在笔之上，核验需要组成笔、特征序列与相应完成规则。三笔有重叠，并不能单独证明一条线段已经终结。', '对图上选中的线段，先核对组成与来源，再查看当前完成状态。线段层与递归走势层的用途不同，不能将初始化线段直接当作所有级别的完整走势。'],
      checks: ['查看线段起止笔及内部组成。', '将证据定位回原始K线范围。', '区分线段尾部与已完成次级走势。'], boundary: '这里不引入新线段算法。规则版本与已知未覆盖情形保留在项目说明中。'},
    {id: 'center', title: '中枢与价格边界', intro: '核心区间与外围极值分别阅读。', chapters: [17, 18, 20, 54], sources: ['formation', 'data'], caseId: 'center-composition',
      paragraphs: ['中枢需要相应级别的完整次级走势构成，其共同重叠部分是核心区间。中枢上沿（ZG）与下沿（ZD）划定这个区间；外围高点（GG）与低点（DD）取自构成中枢的同向走势，不能当作核心边界。', '本项目的中枢从30分钟来源递归后显示在所选周期。查看中枢时，应核对种子构成、延伸记录、来源范围以及各自可知时间；切成日线图不会把它自动升级为日线级别。'],
      checks: ['点选中枢，分别读取上沿、下沿与外围高点、低点。', '展开种子与后续构成，检查完成条件。', '区分触边、离开、回试与中枢的新生或扩张。'], boundary: '只凭价格越界或三根K线重叠，不能替代完整的中枢构成证据。'},
    {id: 'timeframe', title: '周期、级别与区间套', intro: '时间采样与结构递归是两条坐标。', chapters: [35, 37, 44, 61, 63], sources: ['nesting', 'data'], caseId: 'linked-periods',
      paragraphs: ['30分钟、60分钟、日线和周线表示每根K线覆盖的时间。L0、L1等表示结构递归层次。四个周期不能直接当作四个理论级别，也不能当作四份独立确认。', '区间下钻需要同来源、同复权且时间相容的数据。内部结构必须属于被查看的末段，时间重叠或价格接近不能单独证明组成归属。原著的小转大必要条件也不能改写成必然转折。'],
      checks: ['记下当前K线周期和L级别。', '定位末段后再看其真实内部组成。', '下钻后核对时点，并用返回路径恢复。'], boundary: '目前最低来源为30分钟。更细结构没有输入时保留缺口。'},
    {id: 'divergence', title: '力度与背驰观察', intro: '先检查比较资格，再读测量。', chapters: [15, 24, 25, 37, 43, 44, 61], sources: ['force', 'formation', 'nesting'], caseId: 'force-observation',
      paragraphs: ['趋势背驰先核对同级独立中枢、末段完整次级走势、新极值和实际组成归属。盘整比较另列，不能因为同一中枢的一次同向波动力度减弱，就直接写成一类点。', 'MACD与均线测量是辅助证据。要固定比较的前后段、方向、时间窗口与参数，再看结果；一个区间内的柱面积或均线面积不等于对原著完整力度定义的认证。', '测量不适用、缺少输入、已测但未减弱、不同工具意见相反，是不同情况。向前回放只使用当前前缀内的证据，后发信息不能补入更早的判断。'],
      checks: ['打开一组力度观察，确认趋势或盘整类型。', '分别定位前段、后段与所属中枢。', '展开内部依据，记录缺口或分歧。'], boundary: '辅助指标减弱不单独证明转折，更不保证价格结果。'},
    {id: 'signals', title: '一二三类点与形成状态', intro: '形成事实与后续价格事件分开记录。', chapters: [20, 21, 24, 25, 37, 43, 53, 54, 61, 101], sources: ['formation', 'nesting'], caseId: 'signal-evidence',
      paragraphs: ['一类点核对趋势及末段结构与力度；二类点核对适用起点、首次反弹或回落、首次回试；三类点核对具体中枢、完整离开与第一次完整反向回试。每一类都按自己的条件核验，二、三类可以同点并分别说明。', '已形成（formed）表示通过已声明的结构与方法条件；未形成（not_formed）表示至少一个明确条件不满足；形成中（forming）只用于尚未完成的当前尾部，且没有已经失败的条件。', '形成后的价格重入中枢、越过原点位等事件另列。后续价格事件不倒写历史形成事实，也不把当时未形成的点补成已形成。数据或测量错误应报告缺口，不能当成“未形成”。'],
      checks: ['打开具体信号，读取本类条件与实际L级别。', '区分极值时间、形成可知时刻和后续价格事件时间。', '核对真实价格；显示四舍五入不改变相等或严格越界条件。'], boundary: '已形成不等于当前可交易或未来获利；教程不会把教学案例预填成已形成点。'},
    {id: 'replay', title: '历史回放与观察笔记', intro: '先记当时证据，再推进下一根。', chapters: [32, 41, 61, 69], sources: ['data', 'formation', 'help'], caseId: 'prefix-review',
      paragraphs: ['历史回放只把所选观察时点内已经完整的K线送入同一引擎。图表可见范围只影响看图窗口，不能把窗口内K线误当成全部计算输入。', '逐步推进前先写下已形成结构、当前未完成尾部、缺少条件和下一步观察。推进后检查新增证据从何而来，避免用最终图形替代当时判断。', '依赖可知时刻是证据的时间界限；没有历史到达批次，不能据此声称已经证明实盘首次发布时刻。'],
      checks: ['选择明确的已收盘观察时点。', '用同一前缀定位对象并记下条件。', '推进后比较新证据；回到原图核对笔记锚点。'], boundary: '学习清单是个人自评，不给出自动正确率、收益或原著认证。'}
  ];
  const guides = [
    {id: 'start', title: '开始一次分析', text: '从搜索打开证券，或使用本机已加载数据。先核对名称、代码、来源、复权、K线周期和截至时间。没有数据的周期会保留缺口。', steps: ['从分析页搜索证券或打开本机案例。', '查看数据身份和最新完整K线时刻。', '阅读当前结构，再打开下一步观察。'], topic: 'timeframe'},
    {id: 'layers', title: '图层、指标与阅读密度', text: '笔、线段、中枢和信号图层控制显示。简明阅读保留状态与缺口，专业数值可以按需展开；显示设置不会重新定义结构。', steps: ['逐一切换图层，辨认对象。', '点具体结构查看详细证据。', '需要量能或MACD时再开启副图。'], topic: 'stroke'},
    {id: 'details', title: '点对象，核对依据', text: '点笔、线段、中枢或信号，从状态、时间、价格与组成读起，再看条件、缺项和来源定位。点位无法准确投影时，保留待定位说明。', steps: ['点图上对象或解读中的依据入口。', '核对发生时间和可知时间。', '定位后用返回动作恢复视窗。'], topic: 'signals'},
    {id: 'focus', title: '专注看图与返回', text: '全屏用于集中看价格、成交量和MACD。缩放与拖动只改变视窗；依据定位、全屏退出和学习返回应保留原有观察上下文。', steps: ['进入全屏，调整适合自己的显示。', '在选定对象的证据范围内观察。', '退出全屏或返回原视窗继续阅读。'], topic: 'replay'},
    {id: 'periods', title: '切周期与下钻', text: '周期卡切换主图。区间下钻只使用兼容且已加载的更细数据；保持同一观察时点，分别检查每张图最后完整K线。', steps: ['先区分图表周期与L级别。', '选区间后查看更细周期。', '用返回链恢复原证券与范围。'], topic: 'timeframe'},
    {id: 'force', title: '测量与比力度', text: '先明确两个比较区间，再阅读方向、测量参数、数值和缺口。手工测量或两笔比较是观察工具，不能单独替代背驰的结构资格。', steps: ['明确前段与后段并核对方向。', '查看指标与结构是否可比。', '记录分歧，结束工具后回到普通选择。'], topic: 'divergence'},
    {id: 'watch', title: '自选与连续浏览', text: '自选用于组织自己的观察范围。排序、分组和上下只浏览沿用已有数据；没有缓存或没有加载的周期保持缺数据状态。', steps: ['将当前证券加入自选。', '按自己的观察顺序整理。', '保留周期连续查看并核对各自截至时间。'], topic: 'timeframe'},
    {id: 'records', title: '笔记、学习记录与备份', text: '图表笔记绑定图上位置，学习笔记记录概念理解。学习记录保存在当前浏览器，可单独导出恢复；完整工作区备份还应包括数据、自选和显示偏好。', steps: ['先保存当前观察或学习记录。', '导出后检查文件实际覆盖范围。', '在新环境导入并逐项读回。'], topic: 'replay'},
    {id: 'market-context', title: '市场环境：先确定观察范围', text: '指数表现、市场波动和利率描述不同侧面。先写明市场、成分范围和截至日期，再判断当前证据支持什么。概览只代表其实际覆盖的证券，不能把自选样本外推成全市场。', steps: ['先选市场或指数，核对覆盖说明。', '分开阅读涨跌、波动与利率，保留相反线索。', '再进入具体证券，核对它自己的数据时点。'], topic: 'timeframe', sources: ['data', 'cboe', 'yield']},
    {id: 'industry-context', title: '行业：分清相对表现与资金流向', text: '行业相对强弱是在相同区间与基准比较价格表现；成交额变化描述交易活跃度。二者都不能单独证明新增资金净流入。行业内公司的经营模式、权重和数据覆盖也可能不同。', steps: ['固定行业分类、观察区间与比较基准。', '先看行业整体，再检查成分股是否普遍一致。', '没有资金流数据时，只写相对表现和成交事实。'], topic: 'timeframe', sources: ['data']},
    {id: 'fundamental-context', title: '基本面：把公司与价格分开看', text: '业务、盈利、现金流、负债和估值回答公司层面的问题；图表结构回答价格在给定输入下怎样组织。阅读财务信息时核对报告期、币种与会计口径，预测与已披露事实分开记录。词典收录这些概念，不代表工作台已经接入相应财务数据。', steps: ['从公司披露辨认业务与主要风险。', '把利润、现金流和负债放在同一期间核对。', '回到图表时另列结构条件，不用单个评级替代依据。'], topic: 'signals', sources: ['financials', 'pe']},
    {id: 'research-chain', title: '把环境、行业、公司与结构连起来', text: '四层资料应各自回答一个问题：环境约束是什么，行业相对表现怎样，公司经营事实如何，当前价格结构具备哪些条件。它们可能不一致。把冲突和待补证据写出来，比把四个标签相加成确定结论更有用。', steps: ['在同一记录中注明各层证据的范围与日期。', '分别列支持、反证和缺口，避免同源指标重复计数。', '形成条件式观察计划，再用回放核对变化。'], topic: 'replay', sources: ['data', 'formation', 'limits']}
  ];
  // These examples are verbal, original schematics, not historical prices.
  const evidenceTerms = [
    ['raw_candle', '输入与时序', '原始K线', '数据源提供的开、高、低、收与时间等记录。', '一根30分钟K线代表该采样区间，尚未收盘时不能当完整输入。', '来源、复权、时间语义不同的K线不能直接混用。', 'inclusion'],
    ['closed_prefix', '输入与时序', '已收盘前缀', '在观察时点前已完整可用的有序K线集合。', '回放向前一步加入一根完整K线，随后重新查看结构。', '图上只显示最近50根，不表示引擎只计算50根。', 'replay'],
    ['inclusion', '输入与时序', '包含关系', '相邻高低区间中，一个包住另一个的关系。', '先合并一对区间，再用新结果与下一根重新比较。', '包含不满足任意传递；合并方向需要证据。', 'inclusion'],
    ['source_mapping', '输入与时序', '来源映射', '把处理后对象对应回原始记录范围。', '点一条线段，沿组成查看它覆盖的原始K线。', '无法精确映射时不能随便吸附到附近K线。', 'inclusion'],
    ['event_time', '输入与时序', '发生时间', '价格极值或结构位置所在的原始时间。', '顶分型的尖端出现在中间K线。', '尖端所在时间可能早于分型可知时间。', 'fractal'],
    ['known_at', '输入与时序', '可知时间', '所依赖的证据已具备时的时间界限。', '右侧K线完成后，才能核对相应分型条件。', '依赖界限不等于已经证明实盘首次发布。', 'replay'],
    ['as_of', '输入与时序', '观察时点', '这一次计算所使用信息的截止位置。', '在历史时点打开详情，只读该前缀内的证据。', '后来得到的确认不能填回更早时点。', 'replay'],
    ['adjustment', '输入与时序', '复权口径', '价格序列如何处理除权除息等变化的声明。', '切换图周期前检查是否使用一致复权。', '不同口径不视为同一输入。', 'timeframe'],
    ['source_gap', '输入与时序', '数据缺口', '组成计算所需的输入缺失、冲突或不可用。', '缺少兼容30分钟数据时，中枢来源保持待核。', '缺口不应变成零值或“未形成”。', 'timeframe'],
    ['fractal', '结构与组成', '顶底分型', '包含处理后，由相邻三个区间共同确定的局部顶底。', '顶分型的中间高点与低点均高于两侧。', '分型不能直接替代买卖点。', 'fractal'],
    ['stroke', '结构与组成', '笔', '按声明规则连接有效顶底分型的方向结构。', '检查两个端点及分型间隔，而不是只画极值连线。', '最后一笔可能尚在形成。', 'stroke'],
    ['segment', '结构与组成', '线段', '由笔及其特征关系构成的更大方向结构。', '展开组成笔和完成证据。', '三笔重叠不单独证明线段终结。', 'segment'],
    ['feature_sequence', '结构与组成', '特征序列', '按选定线段方向，组织相关反向笔的区间序列。', '核验线段终结时查看相应特征条件。', '具体缺口与完成规则以本项目版本为准。', 'segment'],
    ['complete_subtype', '结构与组成', '完整次级走势', '在所论级别下，已具备完成证据的下一级走势类型。', '三类点离开与首次回试均需核对该条件。', '一笔或初始化线段不自动等于完整次级走势。', 'center'],
    ['center', '结构与组成', '中枢', '相应级别已完成次级走势的共同重叠区间。', '展开种子组成再核对核心边界。', '不是任意三根K线的重叠。', 'center'],
    ['zg_zd', '结构与组成', '中枢上沿 / 下沿（ZG / ZD）', '中枢共同重叠区间的上边界与下边界。', '三买回试低点需与具体中枢上沿严格比较。', '显示上的舍入相同不等于原始数值相等。', 'center'],
    ['gg_dd', '结构与组成', '外围高点 / 低点（GG / DD）', '构成中枢的同向走势中的最高价与最低价。', '背驰后观察时分别标出外围高低点与核心边界。', '不能把外围高低点当作中枢上沿或下沿。', 'center'],
    ['extension', '结构与组成', '中枢延伸', '后续结构仍与既有中枢维持相应重叠关系。', '查看新增构成与原核心的实际关系。', '不能因为时间变长就推断扩张或新生。', 'center'],
    ['expansion', '结构与组成', '中枢扩张', '相邻中枢及外围关系形成更高层结构的情形。', '分开检查核心是否分离与外围是否重叠。', '依赖实际组成与递归规则，不能只看色框靠近。', 'center'],
    ['trend', '结构与组成', '趋势与盘整', '在指定结构级别上，按中枢数量与关系描述走势类型。', '先明确同级独立中枢，再讨论趋势背驰。', '视觉上持续上涨不单独证明该级别趋势资格。', 'divergence'],
    ['timeframe', '周期与内部', 'K线周期', '每根K线覆盖的时间采样区间。', '日线与30分钟图展示相同证券的不同采样。', '周期不能直接换算为L级别。', 'timeframe'],
    ['level', '周期与内部', '结构级别', '递归组成中的层次，本项目用L0、L1等表达。', '切L级别时，查看该层实际中枢与走势组成。', '四图同源不代表四层独立确认。', 'timeframe'],
    ['nesting', '周期与内部', '结构嵌套', '更细结构确实属于所论末段的组成关系。', '点内部依据，沿归属节点定位区间。', '只有时间重叠不证明归属。', 'timeframe'],
    ['interval', '周期与内部', '区间套', '围绕选定末段，继续核对其内部结构与候选。', '定位末段后下钻到已加载的兼容周期。', '缺少更细数据时不能声称定位到唯一一笔。', 'timeframe'],
    ['small_turn_big', '周期与内部', '小转大', '由较小层级变化发展为较大层级转折的讨论。', '保留最后次级中枢的第三类点条件供核对。', '必要条件不能当成充分条件。', 'timeframe'],
    ['trend_divergence', '力度与条件', '趋势背驰', '具备同级趋势资格后，对指定末段结构与力度的核验。', '先核对两个独立中枢和实际新极值，再比较力度。', 'MACD减弱不单独认证趋势背驰。', 'divergence'],
    ['consolidation_divergence', '力度与条件', '盘整背驰观察', '围绕同一中枢的指定同向波动作比较。', '比较离开前后的对应波动。', '不能直接升级为一类点或更大级转折。', 'divergence'],
    ['macd_area', '力度与条件', 'MACD区间面积', '在固定参数、方向和边界内对柱值作辅助测量。', '打开比较，分别核对前后段的测量窗口。', '采样不适用或窗口缺失时保留不可比。', 'divergence'],
    ['ma_area', '力度与条件', '均线区间观察', '在声明的区间内测量均线分离等辅助关系。', '多段交叉或边界截断应保留在说明中。', '不冒充原著全部缠绕面积或未完走势最终力度。', 'divergence'],
    ['first', '力度与条件', '一类点', '围绕指定趋势末段、反向转折及力度条件的买卖点类型。', '先展开趋势资格，再看末段和内部依据。', '不得由一个底分型或柱面积缩小直接命名。', 'signals'],
    ['second', '力度与条件', '二类点', '围绕适用起点与第一次完整反弹、回试核验的类型。', '查看起点归属以及首次回试的组成。', '起点不一律要求同级一类；越过原价不单独否定所有二类。', 'signals'],
    ['third', '力度与条件', '三类点', '离开具体中枢后的第一次完整反向回试满足不触核心条件的类型。', '三买低点与中枢上沿、三卖高点与中枢下沿分别严格比较。', '触及边界不满足不触枢条件；只突破不够。', 'signals'],
    ['first_retest', '力度与条件', '首次回试', '所核离开之后第一次满足定义的反向完整走势。', '检查离开、回试的连续组成与时间顺序。', '不能跳过失败的第一次，改选后面更好看的回试。', 'signals'],
    ['formed', '形成与复盘', '已形成 · formed', '本次具名结构通过已声明的条件与方法。', '形成后仍需继续观察价格事件。', '已形成不等于当前可交易或将获利。', 'signals'],
    ['forming', '形成与复盘', '形成中 · forming', '当前未完成尾部尚缺完成证据，且没有已经失败的条件。', '等待本次尾部完成后重新核验。', '不能给已经失败或被替代的历史假设永久保留形成中。', 'signals'],
    ['not_formed', '形成与复盘', '未形成 · not_formed', '至少一条明确结构或测量条件没有满足。', '展开哪一条件、哪个数值与哪一对象没有通过。', '缺数据和计算错误应报告错误或缺口，不能混入未形成。', 'signals'],
    ['price_followup', '形成与复盘', '后续价格事件', '形成判断之后观察到的越界、重入等独立事件。', '已形成点后价格重入中枢，分别记录两件事的时间。', '不能倒写或抹除原来的形成事实。', 'signals'],
    ['conditional_branch', '形成与复盘', '条件分支', '对下一步需要观察的条件作分别说明。', '列出回到区间、继续离开或条件未齐时分别核对什么。', '条件示意不是确定的未来价格路径。', 'replay'],
    ['replay', '形成与复盘', '前缀回放', '按观察时点推进完整输入，并调用同一引擎查看变化。', '先记当前证据，再向前一步。', '没有历史到达记录，不宣称证明实盘首次出现。', 'replay'],
    ['synthetic', '形成与复盘', '合成教学案例', '为观察结构而构造的明确标识数据。', '从学习页打开内置案例，再查看实际引擎输出。', '不是历史行情、原图精确转录或算法标准答案。', 'replay']
  ].map(([id, group, title, definition, example, boundary, topic]) => ({id, group, title, definition, example, boundary, topic}));
  // The main dictionary follows the observed subject coverage, with independently
  // written definitions. Its presence does not enable a market or financial API.
  const glossary = [
    ['risk_on', '市场环境', "逐利（Risk-on）", '市场参与者更愿意承担价格波动和信用风险的一种环境描述。', '同一阶段，风险资产相对走强，可作为风险偏好变化的一条线索。', '不是某只股票必须上涨，也不是固定仓位指令。'],
    ['neutral', '市场环境', "观望（Neutral）", '当前证据混合或方向不清时，保留中性判断的状态。', '指数上涨而多数成分走弱时，先记录分歧。', '不表示价格不会变化，也不等于系统已经核实零风险。'],
    ['risk_off', '市场环境', "避险（Risk-off）", '参与者更看重流动性和风险控制的环境描述。', '风险资产承压、部分避险资产相对占优时，可记录这种组合。', '不等于所有股票都会下跌，各类资产也可能同时下跌。'],
    ['market_state', '市场环境', "市场状态", '用具名数据与规则概括某一市场在某时点的环境。', '记录“某指数、日线、截至某日”，再说明当前结构与波动。', '标签依赖模型和样本；一个指数不能代表全部证券。'],
    ['fear_greed', '市场环境', "恐慌贪婪指数", '把若干情绪或市场指标合成的情绪刻度名称。', '阅读一个情绪数值时，同时查看发布方、组成指标与日期。', '不同发布方口径不同；极端情绪不保证立即反转。'],
    ['vix', '市场环境', "VIX（恐慌指数）", '由标普500指数期权价格推算的未来约30天预期波动率指标。', 'VIX上升说明期权定价隐含的预期波动加大。', '不直接给出涨跌方向，也不等于未来实际波动。', null, ['cboe']],
    ['volatility', '市场环境', "波动率", '价格收益变化幅度的统计描述，需说明窗口和计算方式。', '同样的累计涨幅，日间起伏更大的序列可能有更高历史波动。', '波动大不等于收益高；历史与隐含波动不能混称。'],
    ['basis_point', '市场环境', "基点（bp）", '表示利率等百分数变化的单位：1bp为0.01个百分点。', '利率从3.20%到3.45%，增加25bp。', '25bp不是增加25%，也不是所有价格的最小变动单位。'],
    ['treasury_10y', '市场环境', "10 年期美债利率", '美国国债10年期限的收益率报价，常用于观察长期美元利率。', '比较两天数据时，使用同一来源的10年期恒定期限收益率。', '收益率不是债券票息，变化也不只由一个因素决定。', null, ['yield']],
    ['yield_spread', '市场环境', "10Y-2Y 利差", '10年期美债收益率减去2年期美债收益率。', '若分别为3.8%与4.1%，利差为−0.3个百分点，即−30bp。', '需同日同口径；一个利差数值不能确定衰退时间。', null, ['yield']],
    ['inversion', '市场环境', "倒挂", '所比较期限中，较长期限收益率低于较短期限的情形。', '10Y-2Y小于零时，可称这两个期限的收益率倒挂。', '必须写明期限；不保证马上发生衰退或股市下跌。', null, ['yield']],
    ['offense_defense', '市场环境', "进攻板块 / 防御板块", '按对经济活动与风险偏好的敏感程度作的相对分类。', '比较一个行业在增长放缓期与整体市场的表现。', '分类会随商业模式与阶段变化；防御不等于不会亏损。'],
    ['relative_strength', '市场环境', "相对强弱", '同一期间内，一项资产相对具名基准的价格表现。', '某股跌2%、基准跌5%，该区间相对占优，但绝对收益仍为负。', '不等于RSI，也不能仅凭价格推断净资金流入。'],
    ['hmm', '市场环境', "统计模型（隐马尔可夫模型）", '用不可直接观测的状态及状态转移解释观测序列的一类统计模型。', '研究者可用历史收益与波动拟合若干状态，再检查样本外结果。', '状态名称由建模者解释，不是已知真相；本站未据此新增计算。'],
    ['constituents', '市场与工具', "成分股", '按指数或组合的规则被纳入的证券。', '比较指数与自选时，先确认各自包含哪些证券。', '成分和权重会调整；当前名单不能当作历史名单。'],
    ['sp500', '市场与工具', "标普 500", '由S&P DJI编制、覆盖美国大型公司的一项股票指数。', '用它作比较基准时，注明价格指数还是含股息收益版本。', '它不是全部美股，各公司权重也不相等。', null, ['sp500']],
    ['nasdaq100', '市场与工具', "纳斯达克 100", '覆盖纳斯达克上市大型非金融公司的指数。', '研究科技股表现时，可把它与更广市场基准分别比较。', '不是纳斯达克全部上市证券，也不只包含科技企业。', null, ['nasdaq']],
    ['csi300', '市场与工具', "沪深 300", '由沪深市场中规模大、流动性好的代表性证券组成的A股指数。', '分析A股大盘股时，先核对沪深300的实际成分和权重。', '指数变化不代表所有A股同步变化，历史成分须按当时名单。'],
    ['hang_seng', '市场与工具', "恒生指数", '反映香港市场代表性大型及流动性较好股票表现的指数。', '观察港股时，将指数表现与所研究公司的业务和股价分别记录。', '不能把恒生指数等同全部香港上市股票。', null, ['hsi']],
    ['fundamentals', '公司与财务', "基本面", '公司的业务、竞争、财务和治理等经营事实。', '把收入增长、现金流和负债与年报附注一起核对。', '好公司与合适价格是不同问题；结构信号不能替代财务核查。', null, ['financials']],
    ['composite_grade', '公司与财务', "综合等级（A+ ~ F）", '某一评分体系把多个维度汇总后的分档名称。', '看到A级时，先查看指标、权重、同业样本与更新时间。', '不同平台等级不可直接互换；本站未将第三方等级当作事实。'],
    ['financial_health', '公司与财务', "财务稳健", '从偿债、现金流和资本结构等方面讨论企业的承受能力。', '利润增长时仍检查经营现金流与短期到期债务。', '单个比率不能证明没有财务风险，行业差异必须保留。', null, ['financials']],
    ['percentile', '公司与财务', "百分位", '一个数值在指定样本排序中的相对位置。', '同业第80百分位需说明样本范围、指标方向和日期。', '不是80%的收益概率；样本变化会改变位置。'],
    ['same_industry', '公司与财务', "同行业", '依据具名分类标准，被放在同一行业的公司集合。', '比较毛利率前，先看产品、收入确认与业务结构是否相近。', '分类相同不保证商业模式或会计口径可比。'],
    ['valuation', '公司与财务', "估值", '把价格与经营、资产、现金流或可比对象联系起来的评估。', '比较PE时区分历史盈利与预测盈利，并写明基准期。', '估值是带假设的判断，不是确定未来价格。', null, ['pe']],
    ['pe_ratio', '公司与财务', "市盈率（PE）", '每股价格除以同一口径每股收益的倍数。', '股价24、每股收益2时，PE为12倍，这是示意算术。', '亏损或盈利异常时比值可能不适用；低PE不自动表示便宜。', null, ['pe']],
    ['growth', '公司与财务', "成长", '在具名期间内，收入、利润或业务量等指标的变化。', '收入同比增长时，同时核对是否来自并表、价格或销量。', '必须注明指标与基期；增长不等于质量好或估值合理。', null, ['financials']],
    ['profitability', '公司与财务', "盈利能力", '企业把收入、资产或投入资本转化为利润的能力。', '将利润率与费用、资本投入放在同一期间观察。', '会计利润不等于现金，跨行业比较需调整口径。', null, ['financials']],
    ['momentum', '公司与财务', "动量", '某指标在一段时间内延续变化方向或强度的描述。', '讨论价格动量时明确回看区间，讨论盈利动量时明确预测变化。', '不同定义不能混用；过去延续不保证未来延续。'],
    ['eps', '公司与财务', "EPS（每股收益）", '按会计口径归属于每一普通股的盈利，需区分基本与稀释值。', '比较两年EPS时，核对股数变化、拆股及一次性项目。', 'EPS不是每股现金，也不等于公司一定会分配的股息。', null, ['financials', 'pe']],
    ['estimate_revision', '公司与财务', "盈利预期修正", '同一预测对象与期间的盈利估计随新信息调整。', '比较同一财年EPS预测的两次版本，而不是把不同财年直接相减。', '修正仍是预测，不是公司已实现业绩。'],
    ['broker_rating', '公司与财务', "券商评级", '券商研究体系对证券相对表现或投资价值给出的意见标签。', '阅读“增持”时查看报告日期、比较基准与评级期限。', '各机构尺度不同，评级不是收益保证。'],
    ['structure_signal', '结构阅读', "结构信号", '依具名结构与条件得到的观察记录。', '点开信号，核对级别、依赖对象、形成条件和时点。', '颜色或名称不替代证据，也不直接构成交易指令。', 'signals'],
    ['pending', '结构阅读', "待确认", '证据尚未足够支持所讨论结论的状态描述。', '一个未完成尾部仍缺右侧证据，需继续观察。', '不与本项目forming简单等同；已经失败的条件不能长期挂起。', 'signals'],
    ['formation_date', '结构阅读', "成立日", '所讨论条件具备证据的日期，需与价格端点日期分开。', '端点在前一日，但完成证据在后一日才具备。', '依赖可知时刻不等于已证明实盘首次推送日。', 'signals'],
    ['position_size', '市场与工具', "仓位", '按具名资产或账户范围计算的持有暴露。', '讨论股票仓位时说明按市值、成本还是风险敞口衡量。', '同一比例可能包含不同杠杆与集中度；本站词典不代管资金。'],
    ['drawdown', '市场与工具', "回撤", '从先前高点到后续低点的下行幅度，需给定序列与期间。', '净值由1.00降至0.90，对应这一段10%的回撤。', '价格回撤不一定等于含现金与交易的账户回撤。'],
    ['forward_adjustment', '市场与工具', "前复权", '以较近价格为参照，对历史价格作除权除息调整的一种口径。', '复盘时保留所用复权版本，避免后来调整改变历史输入。', '不是原始成交价；不同平台因子和回溯版本可能不同。', 'timeframe'],
    ['signal_rules', '结构阅读', "买卖点口径", '对级别、组成、严格边界与完成条件的具体声明。', '三买核对具体中枢、完整离开与第一次完整回试。', '不同软件同名点未必同定义；本项目全部计算须独立核验。', 'signals'],
    ['ma', '市场与工具', "均线（MA）", '把一定窗口内的价格按具名方式平均得到的序列。', '比较两条均线时固定价格字段、周期和窗口。', '均线滞后于输入变化，交叉不单独证明缠论转折。', 'divergence'],
    ['ema', '市场与工具', "指数均线（EMA）", '对近期数据通常赋予更高权重的递归平滑序列。', '核对EMA结果时，同时核对平滑系数和初始值。', '相同名称不保证不同平台的启动结果完全相同。', 'divergence'],
    ['boll', '市场与工具', "布林带（BOLL）", '围绕一条中轨，按指定窗口波动幅度形成上下轨的指标。', '查看触轨时同时记录窗口、倍数与价格字段。', '触及上轨不自动看跌，下轨也不是保证有效的支撑。', 'divergence'],
    ['wyckoff', '威科夫', "威科夫方法（Wyckoff）", '结合价格、成交量与区间阶段来研究供需关系的方法。', '在一个区间内比较推进和回试，而非只给一根K线命名。', '属于另一分析框架，本站未将其标记等同缠论买卖点。', null, ['wyckoff']],
    ['trading_range', '威科夫', "交易区间（Trading range）", '价格在可辨上下边界之间反复运行的观察范围。', '先画出研究区间，再记录突破与回到区间的实际过程。', '区间本身不证明吸筹或派发。', null, ['wyckoff']],
    ['ps', '威科夫', "初步支撑（PS）", '威科夫语境下，下跌过程中开始显出承接的早期现象。', '观察下行推进与成交变化是否出现不同以往的反应。', '不能只凭一次放量断言底部完成。', null, ['wyckoff']],
    ['sc', '威科夫', "卖出高潮（SC）", '用于讨论下跌末段集中卖出与承接的一种事件名称。', '把急跌后的反弹与后续测试放在一起复核。', '大阴线不必然是卖出高潮，名称不保证已见最低点。', null, ['wyckoff']],
    ['ar', '威科夫', "自动反弹（AR）", '集中下行压力释放后出现、帮助观察区间边界的反弹。', '用反弹高位与此前低位勾勒暂定研究区间。', '反弹不证明长期上升已开始。', null, ['wyckoff']],
    ['st', '威科夫', "二次测试（ST）", '返回前期关键区域，检查原供需压力是否仍在的动作。', '将测试与前一次接近该区域时的价格及成交表现比较。', '第二次到达并不自动构成有效测试结论。', null, ['wyckoff']],
    ['spring', '威科夫', "弹簧 / 震仓（Spring）", '暂时下探交易区间下方后返回区间的研究情形。', '记录下探、返回及随后测试的先后顺序。', '假突破标签需后续证据；不是任何跌破都能称为震仓。', null, ['wyckoff']],
    ['test', '威科夫', "测试（Test）", '在关键区域通过再次运行来检查供需的过程。', '观察价格接近前低时的推进幅度与成交是否改变。', '测试是待复核事件，不是系统给出的确定答案。', null, ['wyckoff']],
    ['sos', '威科夫', "强势信号（SOS）", '区间研究中，价格推进显出需求相对占优的现象。', '观察向上推进能否获得后续回试支持。', '不等于缠论三买，单根突破也不足以证明。', null, ['wyckoff']],
    ['lps', '威科夫', "最后支撑点（LPS）", '强势背景中回落时承接相对占优的一种研究标签。', '把回落与此前推进比较，并继续记录实际后续。', '“最后”是框架命名，不保证再无更低价格。', null, ['wyckoff']],
    ['bu', '威科夫', "回踩确认（BU）", '向上离开区间后返回其附近进行观察的情形。', '记录返回区间边缘时价格能否停留或再次推进。', '不是所有回踩都成功，也不替代完整次级走势条件。', null, ['wyckoff']],
    ['psy', '威科夫', "初步供给（PSY）", '上涨过程中开始出现供给压力的早期现象。', '观察上行仍持续时，成交与推进效果是否开始失配。', '不代表上涨马上结束。', null, ['wyckoff']],
    ['bc', '威科夫', "买入高潮（BC）", '用于讨论上涨末段集中买入与供给反应的事件名称。', '把急涨、随后反应与后续测试共同记录。', '放量上涨不必然是顶部。', null, ['wyckoff']],
    ['ut', '威科夫', "冲高回落（UT）", '越过研究区间上沿后又回落的一种观察情形。', '固定区间后记录越界和返回，不事后移动边界。', '不证明存在操纵者，也不保证立即下跌。', null, ['wyckoff']],
    ['utad', '威科夫', "派发后冲高（UTAD）", '派发研究中后期越过区间上沿并返回的假设情形。', '需结合整个区间阶段核对，而不是从一次上影线推断。', '阶段判断可能变化，不能据此证明主力已经完成派发。', null, ['wyckoff']],
    ['sow', '威科夫', "弱势信号（SOW）", '区间研究中，下行推进显出供给相对占优的现象。', '观察跌破后反弹能否收复研究区间。', '不等于任何特定级别的缠论卖点。', null, ['wyckoff']],
    ['lpsy', '威科夫', "最后供给点（LPSY）", '弱势背景中，反弹遇到供给压力的一种研究标签。', '比较反弹与此前下行，并记录后续是否支持原假设。', '“最后”不保证再无更高价，必须保留反证。', null, ['wyckoff']],
    ['smc', 'SMC', "SMC（Smart Money Concepts，聪明钱概念）", '围绕摆动结构、流动性与价格区间的一组分析术语。', '先声明所采用实现，再研究它怎样定义结构与区间。', '名称不证明能够识别真实机构订单；本站未新增该套算法。', null, ['smc']],
    ['bos', 'SMC', "结构突破（BOS）", '按指定摆动规则，价格沿原方向越过参考结构边界的标签。', '先确定参考高点与确认规则，再记录是否越过。', '边界与收盘条件因实现而异，突破不保证延续。', null, ['smc']],
    ['choch', 'SMC', "结构转变（CHoCH）", '价格反向越过所选结构边界，被用作方向变化警示。', '上行摆动中，记录价格是否破坏所选反向参考位。', '警示不等于反转已完成，也不是缠论背驰。', null, ['smc']],
    ['order_block', 'SMC', "订单块（Order Block，OB）", '某些SMC实现对特定推动前价格区间的命名。', '阅读一个订单块时，检查它的区间选取与失效规则。', '仅凭OHLC不能证明该区域存在未成交机构订单。', null, ['smc']],
    ['fvg', 'SMC', "公允价值缺口（Fair Value Gap，FVG）", 'SMC中对特定相邻价格区间不重叠区域的一种命名。', '一个三根K线实现可比较第一与第三根的高低范围。', '并非财务公允价值，也不保证价格必然回补。', null, ['smc']],
    ['equal_high_low', 'SMC', "等高点 / 等低点（EQH / EQL）", '按容差规则，若干摆动高点或低点落在相近位置的标记。', '先固定容差和摆动窗口，再比较两个高点。', '视觉接近不等于数值相同，更不证明挂有多少止损单。', null, ['smc']],
    ['liquidity_sweep', 'SMC', "流动性扫荡（Liquidity Sweep）", '对价格越过参考高低点后返回这一过程的解释性名称。', '记录越界、返回与后续变化，区分事实和供需解释。', 'K线不能独立证明谁触发了哪些真实订单。', null, ['smc']],
    ['premium_discount', 'SMC', "溢价区 / 折价区（Premium / Discount）", '相对选定摆动区间中点，划分上半与下半区域的用语。', '先固定一个高低范围，再注明价格处于其中哪一半。', '它是区间相对位置，不等于公司内在价值高估或低估。', null, ['smc']],
    ['strong_weak_extremes', 'SMC', "强高点 / 弱高点 / 强低点 / 弱低点", '按某一结构实现，给参考极值的预期保留或突破关系作的标签。', '阅读强弱标记时，先核对其方向和摆动定义。', '强弱是模型判断，不保证极值一定守住或被突破。', null, ['smc']],
    ['previous_extremes', 'SMC', "前日 / 前周 / 前月高低点（PDH / PDL / PWH / PWL / PMH / PML）", '前一个完整交易日、周或月的最高与最低价格。', '对日内图标记前一完整交易日高低位，并注明市场时区。', '未结束的本期极值不是前期值；交易时段与复权须一致。', null, ['smc']],
    ['consensus', '公司与财务', "一致预期", '把某个样本内的分析师预测按声明方式汇总的结果。', '阅读一项EPS一致预期时，查看样本数、截止时间和预测财年。', '不是全体投资者共识，也不等于公司承诺。'],
    ['gross_margin', '公司与财务', "毛利率", '按同一口径，收入减营业成本后占收入的比例。', '收入100、营业成本65，对应示意毛利率35%。', '费用还未全部扣除；行业分类与成本归集会影响可比性。', null, ['financials']],
    ['operating_margin', '公司与财务', "经营利润率", '具名经营利润占收入的比例，需说明会计定义。', '比较经营利润率时，核对是否剔除一次性项目以及调整方式。', '境内营业利润与不同体系的operating income不应机械互换。', null, ['financials']],
    ['free_cash_flow', '公司与财务', "自由现金流", '在声明口径下，经营现金流扣除必要再投资等后的现金指标。', '采用“经营现金流减资本支出”时，把两项输入分别列出。', 'FCFF、FCFE和简化现金流口径不同；它不等于可全部分红的现金。', null, ['financials']],
    ['analyst_rating', '公司与财务', "分析师评级", '研究人员依其方法作出的证券评价；分布描述只适用于所列样本。', '看评级分布时同时看每份报告的日期、期限与机构。', '评级数量不等于独立证据数量，也不是实际收益统计。'],
    ['move_type', '结构阅读', "走势类型", '在指定结构级别下讨论的上涨、下跌与盘整组织。', '先固定级别与中枢关系，再给当前已完成部分命名。', '外观向上不自动构成该级别上涨趋势。', 'center'],
    ['small_turn_big', '结构阅读', "小转大", '较小层级变化发展为较大层级转折的讨论。', '围绕最后次级中枢及其第三类点继续核对。', '必要条件不等于充分条件，小级变化不必然升级。', 'timeframe'],
    ['expansion', '结构阅读', "中枢扩张", '结合邻近中枢核心与外围关系讨论更大结构的概念。', '分开核对核心分离、外围重叠和实际构成。', '术语在课程演进及不同实现中有差异；不能只看两个色框靠近。', 'center'],
    ['center_levelup', '结构阅读', "中枢扩展", '用来讨论中枢关联并进入更高层次的一种命名。', '先问采用哪一讲、何种级别与组成规则，再讨论是否升级。', '不与扩张、延伸机械互换；本词典不新增引擎判定。', 'center'],
    ['extension', '结构阅读', "中枢延伸", '后续结构与已有核心仍维持所声明重叠关系的情形。', '检查新增完整构成与原核心是否仍相交。', '持续时间更长，不自动代表级别更高。', 'center'],
    ['new_center', '结构阅读', "中枢新生", '后续完整结构形成另一个具备独立身份的中枢。', '核对新旧中枢的组成、核心与外围关系。', '单次离开旧核心不足以证明新中枢已经形成。', 'center'],
    ['turn', '结构阅读', "转折", '在具名对象、级别和条件下，原走势转入另一组织的讨论。', '记录原方向、当前反向结构与尚缺的完成证据。', '局部反弹不自动等于大级别反转，时间与价格结果仍需观察。', 'signals']
  ].map(([id, group, title, definition, example, boundary, topic, refs]) => ({id, group, title, definition, example, boundary, topic: topic || null, sources: refs || []}));
  const readingPaths = [
    {id: 'source-path', title: '原著与整理本怎样对照', text: '从108讲目录选择一个概念，先读独立导读与解释边界，再沿来源定位回读有权限的原件。作者正文、编者注解、后来的工程实现分别记录。', section: 'book', action: '阅读108讲导读', chapters: [17, 20, 24, 63, 67, 71]},
    {id: 'chart-practice', title: '把概念带回图上', text: '用明确标注的合成案例练习包含、分型、笔、线段、中枢和形成条件。先写下当前前缀内的证据，再向前一步；结果由自有引擎实际计算。', section: 'cases', action: '打开图上案例'},
    {id: 'evidence-path', title: '图表证据术语', text: '保留工作台原有40个专用术语，解释输入、观察时点、组成映射、形成状态与复盘。它们与跨市场名词小词典分开检索，旧链接仍可打开。', section: 'evidence', action: '查看40个证据术语'},
    {id: 'review-path', title: '用自己的记录检查理解', text: '九个主题的笔记与案例自评保存到当前浏览器，可单独导出恢复。自评只代表完成了自己的核对，不是系统评分或理论认证。', section: 'records', action: '打开学习记录'}
  ];
  const courses = ['inclusion', 'fractal', 'stroke', 'segment', 'center', 'divergence'].map(id => ({...topics.find(row => row.id === id), recordTopic: id}));
  courses.push({id: 'macd', recordTopic: 'divergence', title: 'MACD：背驰的辅助观察', intro: '固定比较对象，区分测量与结构资格。', chapters: [24, 25, 43, 63], sources: ['force', 'nesting'], caseId: 'force-observation', paragraphs: ['MACD由价格序列经平滑运算产生。阅读DIF、DEA与柱值时，应保留周期、参数、初始方式和比较窗口；同一名称不代表不同平台的启动数值必然一致。', '先在结构上确定前后两段、方向、级别与所属中枢，再比较与它们对应的同向柱组。一个结构区间可能对应多组柱，不能为了得到较小面积而只截取其中一组。', '原著把MACD用作辅助。当前尾段尚未完成时，其最终面积仍未知；较大周期便于阅读，不保证与更细周期逐柱计算完全等价。'], checks: ['记录所用周期与MACD参数。', '先核对趋势或盘整的比较资格。', '将前后段来源与全部对应柱组分别定位。'], boundary: '柱面积减弱不单独等于严格背驰，更不自动确认一类点或未来转折。'});
  courses.push(...['signals', 'timeframe'].map(id => ({...topics.find(row => row.id === id), recordTopic: id})));
  const cases = [
    {id: 'inclusion-fractal', title: '从包含到分型', datasetId: 'demo-fractal', topics: ['inclusion', 'fractal'], goal: '先核对原始区间，再观察局部顶底怎样具备证据。', checks: ['确认案例标注为合成数据', '定位一处包含或分型的来源', '区分发生与可知时间']},
    {id: 'stroke-endpoints', title: '笔的端点与确认', datasetId: 'demo-stroke', topics: ['stroke', 'fractal'], goal: '比较两个观察时点里的端点与未完成尾部。', checks: ['核对有效分型与间隔', '定位笔的两个端点', '写下推进前后变化原因']},
    {id: 'center-composition', title: '线段组成与中枢边界', datasetId: 'demo-center', topics: ['segment', 'center'], goal: '分开查看线段与递归中枢的组成、核心和外围。', checks: ['展开组成与完成状态', '分别记录中枢上沿、下沿与外围高点、低点', '核对当前结构级别与30分钟来源']},
    {id: 'linked-periods', title: '同源四周期与级别', datasetId: 'demo-recursion-30m-v11', topics: ['timeframe', 'center'], goal: '用现有同源30分钟、60分钟、日线和周线数据练习切换。', checks: ['记录切换前观察时点', '核对各图最新完整K线', '区分周期与L级别并返回']},
    {id: 'force-observation', title: '力度资格与测量边界', datasetId: 'demo-recursion-30m-v11', topics: ['divergence'], goal: '从实际计算得到的比较中核对区间、参数与缺口。没有可比记录时如实记录。', checks: ['核对趋势或盘整比较类型', '定位实际前后段', '记录指标分歧或不可比原因']},
    {id: 'signal-evidence', title: '形成事实与后续事件', datasetId: 'demo-recursion-30m-v11', topics: ['signals'], goal: '查看同一引擎实际检出的记录与原因，不预设案例一定产生某类点。', checks: ['读取formed/forming/not_formed实际结论', '记录本类条件或未检出原因', '将后续价格事件单列']},
    {id: 'prefix-review', title: '先记录，再推进', datasetId: 'demo-stroke', topics: ['replay'], goal: '在一个较早完整前缀记录观察，然后逐根推进复核。', checks: ['写下当前前缀截至时间', '列出尚缺的条件', '推进后只用新增证据复核']}
  ];
  const chapterTopics = {};
  for (const topic of topics) for (const chapter of topic.chapters) (chapterTopics[chapter] ||= []).push(topic.id);
  return Object.freeze({sources, topics, courses, guides, glossary, evidenceTerms, readingPaths, cases, chapterTopics,
    book: {title: '《缠中说禅：教你炒股票》2015配图校注整理本', scope: '提供108讲的真实标题、逐讲独立导读、具体边界、来源定位和适用的主题/案例路径。未在此托管原书全文、竞品教材或引用图片。正文、编者注解与工程选择分别核对；没有核实的页码和链接不补造。'}});
});

;
/* app/chan-learning-core.js */
(function (root, factory) {
  'use strict';
  const content = typeof module === 'object' && module.exports ? require('./chan-learning-content.js') : root.ChanLearningContent;
  const book = typeof module === 'object' && module.exports ? require('./chan-book-index.js') : root.ChanBookIndex;
  const value = factory(content, book);
  if (typeof module === 'object' && module.exports) module.exports = value;
  if (root) root.ChanLearningCore = value;
})(typeof window !== 'undefined' ? window : null, function (content, book) {
  'use strict';
  const KEY = 'chanlun-product-learning-v1';
  const topicIds = new Set(content.topics.map(row => row.id));
  const caseMap = new Map(content.cases.map(row => [row.id, row]));
  const plain = value => value !== null && typeof value === 'object' && !Array.isArray(value) && [Object.prototype, null].includes(Object.getPrototypeOf(value));
  const fail = message => { throw new Error('学习记录无效：' + message); };
  function object(value, label, fields) {
    if (!plain(value)) fail(label + '须为对象。');
    if (fields && Object.keys(value).some(key => !fields.includes(key))) fail(label + '含未知字段。');
    return value;
  }
  function text(value, max, label) {
    if (typeof value !== 'string' || value.length > max || /[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]/.test(value)) fail(label + '类型或长度不正确。');
    return value;
  }
  function time(value) {
    const parts = typeof value === 'string' && value.match(/^(\d{4})-(\d\d)-(\d\d)T(\d\d):(\d\d):(\d\d)(?:\.\d{1,3})?(Z|[+-]\d\d:\d\d)$/);
    if (!parts || value.length > 40 || +parts[2] < 1 || +parts[2] > 12 || +parts[3] < 1 || +parts[3] > new Date(Date.UTC(+parts[1], +parts[2], 0)).getUTCDate() || +parts[4] > 23 || +parts[5] > 59 || +parts[6] > 59 || !Number.isFinite(Date.parse(value))) fail('保存时间格式不正确。');
    return new Date(value).toISOString();
  }
  function emptyState() { return {version: 2, completed: {}, notes: {}, reviews: {}}; }
  function validateState(input) {
    object(input, '记录', ['version', 'completed', 'notes', 'reviews']);
    if (input.version !== undefined && input.version !== 1 && input.version !== 2) fail('不支持此版本。');
    const value = emptyState();
    const completed = object(input.completed === undefined ? {} : input.completed, '学习进度');
    for (const [id, at] of Object.entries(completed)) {
      if (!topicIds.has(id)) fail('进度包含未知主题。');
      if (at === true) value.completed[id] = true;
      else if (at !== false) value.completed[id] = time(at);
    }
    const notes = object(input.notes === undefined ? {} : input.notes, '笔记');
    for (const [id, note] of Object.entries(notes)) {
      if (!topicIds.has(id)) fail('笔记包含未知主题。');
      if (typeof note === 'string') value.notes[id] = {text: text(note, 4000, '笔记')};
      else {
        object(note, '笔记', ['text', 'updated_at']);
        value.notes[id] = {text: text(note.text, 4000, '笔记')};
        if (note.updated_at !== undefined) value.notes[id].updated_at = time(note.updated_at);
      }
    }
    const reviews = object(input.reviews === undefined ? {} : input.reviews, '案例自评');
    for (const [id, review] of Object.entries(reviews)) {
      const item = caseMap.get(id); if (!item) fail('自评包含未知案例。');
      object(review, '案例自评', ['checks', 'text', 'updated_at']);
      if (!Array.isArray(review.checks) || review.checks.length > item.checks.length || review.checks.some(i => !Number.isInteger(i) || i < 0 || i >= item.checks.length) || new Set(review.checks).size !== review.checks.length) fail('观察清单项无效。');
      value.reviews[id] = {checks: [...review.checks].sort((a, b) => a - b), text: text(review.text, 4000, '复盘笔记')};
      if (review.updated_at !== undefined) value.reviews[id].updated_at = time(review.updated_at);
    }
    return value;
  }
  function topicFor(value) {
    if (topicIds.has(value)) return value;
    const aliases = {confirmation: 'signals', first: 'signals', second: 'signals', third: 'signals', formed: 'signals', forming: 'signals', not_formed: 'signals', price_followup: 'signals', force: 'divergence', nesting: 'timeframe', structural_nesting: 'timeframe'};
    return aliases[value] || content.evidenceTerms?.find(row => row.id === value)?.topic || content.glossary.find(row => row.id === value)?.topic || 'inclusion';
  }
  function search(section, query) {
    if (section === 'book') return book ? book.search(query) : [];
    const rows = section === 'themes' ? content.topics : section === 'courses' ? content.courses || content.topics : section === 'glossary' ? content.glossary : section === 'evidence' ? content.evidenceTerms || [] : section === 'cases' ? content.cases : section === 'reading' ? content.readingPaths || [] : content.guides;
    const needle = String(query || '').trim().toLocaleLowerCase();
    return rows.filter(row => !needle || JSON.stringify(row).toLocaleLowerCase().includes(needle));
  }
  function chapter(number) {
    if (!Number.isInteger(number) || number < 1 || number > 108) throw new Error('请选择1至108讲。');
    const entry = book?.get(number);
    return {number, title: entry?.title || '', summary: entry?.summary || '', boundary: entry?.boundary || '', topics: [...(entry?.topics || content.chapterTopics[number] || [])]};
  }
  function captureReturn(context, viewport, {scrollY = 0, object: sourceObject = null} = {}) {
    if (!context?.dataset || !viewport || !context.snapshot?.input_sha256) return null;
    const selected = viewport.selected;
    return {
      datasetId: context.dataset.id, instrument: context.dataset.instrument_id, name: context.dataset.display_name,
      timeframe: context.dataset.timeframe, asOf: viewport.as_of, clock: context.clock, replayOpen: context.replayOpen===true,
      inputSha: context.snapshot.input_sha256, centerLevel: viewport.centerLevel,
      ...(viewport.structureScope?{structureScope:viewport.structureScope}:{}),
      viewport: {dataset_id: viewport.dataset_id, as_of: viewport.as_of, centerLevel: viewport.centerLevel,
        ...(viewport.structureScope?{structureScope:viewport.structureScope}:{}),
        range: viewport.range ? {...viewport.range} : null,
        selected: selected ? {kind: selected.kind, id: selected.id, geometryKey: selected.geometryKey || null} : null},
      scrollY: Number.isFinite(scrollY) ? Math.max(0, scrollY) : 0,
      object: sourceObject && typeof sourceObject === 'object' ? {kind: String(sourceObject.kind || '').slice(0, 40), id: String(sourceObject.id || '').slice(0, 600), label: String(sourceObject.label || '').slice(0, 120)} : null
    };
  }
  function returnMatches(saved, context) {
    return !!saved && context?.dataset?.id === saved.datasetId && context.step?.as_of === saved.asOf && context.centerLevel === saved.centerLevel && (context.structureScope||'base30m')===(saved.structureScope||'base30m') && context.snapshot?.input_sha256 === saved.inputSha;
  }
  return Object.freeze({KEY, emptyState, validateState, topicFor, search, chapter, captureReturn, returnMatches});
});

;
/* app/chan-learning-experience.js */
(function () {
  'use strict';
  const Content = window.ChanLearningContent, Core = window.ChanLearningCore, Book = window.ChanBookIndex;
  const accountMode = !!document.querySelector?.('meta[name="chanlun-account-mode"]');
  function storageKey() {
    if (!accountMode) return Core.KEY;
    const workspace = window.ChanAccount?.workspaceName;
    if (!workspace) throw new Error('请先登录工作区。');
    return Core.KEY + ':' + workspace;
  }
  const esc = value => String(value ?? '').replace(/[&<>"']/g, ch => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'}[ch]));
  const sections = {guide: '新手入门', glossary: '名词小词典', courses: '缠论入门', book: '缠中说禅108课', reading: '阅读拓展', cases: '图上案例', themes: '进阶主题', evidence: '图表证据术语', records: '学习记录与备份'};
  const period = value => ({'30m': '30分钟', '60m': '60分钟', '1d': '日线', '1w': '周线'}[value] || value || '未知周期');
  const stamp = value => window.ChanCore?.formatTime ? window.ChanCore.formatTime(value, {empty: '未记录'}) : value || '未记录';
  let api = null, workbench = null, host = null, mounted = false, unsubscribe = null;
  let learning = Core?.emptyState(), section = 'home', topicId = 'inclusion', caseId = 'inclusion-fractal', chapterNumber = 62;
  let detailId = '', courseId = '', guideId = '', termId = '', tab = 'basic';
  let query = '', message = '', warning = '', origin = null, busy = false, previousRoute = '', lastLearningHash = '', saveTimer = null, availability = '';

  function notify(text) { message = text; if (api?.toast) api.toast(text); updateStatus(); }
  function updateStatus() {
    const node = host?.querySelector('#chanLearningStatus');
    if (node) { node.textContent = warning || message; node.classList.toggle('learning-warning', !!warning); }
  }
  function persist(next) {
    const clean = Core.validateState(next);
    try { localStorage.setItem(storageKey(), JSON.stringify(clean)); warning = ''; }
    catch { warning = '浏览器未允许保存，当前修改仅在本页。请先导出学习记录。'; }
    learning = clean; updateStatus(); return !warning;
  }
  function exportState() { return Core.validateState(learning || Core.emptyState()); }
  function importState(value) {
    const clean = Core.validateState(value), encoded = JSON.stringify(clean);
    try { localStorage.setItem(storageKey(), encoded); }
    catch { throw new Error('浏览器未允许保存，学习记录没有被替换。请先导出当前记录。'); }
    clearTimeout(saveTimer); learning = clean; warning = ''; message = '学习记录已恢复到当前浏览器。';
    if (mounted) render(); return exportState();
  }
  function readState() {
    try { const value = localStorage.getItem(storageKey()); learning = value ? Core.validateState(JSON.parse(value)) : Core.emptyState(); }
    catch { learning = Core.emptyState(); warning = '原有学习记录暂时无法读取，存储副本已保留。可导入有效备份或先导出当前记录。'; }
  }
  function rememberOrigin(sourceObject) {
    const ctx = workbench?.context?.();
    origin = Core.captureReturn(ctx, workbench?.viewport?.(), {scrollY: window.scrollY, object: sourceObject || ctx?.selected});
  }
  function open(topic, context) {
    if (!mounted && !mount({api: window.ChanApp})) return false;
    const route = location.hash.slice(1).split('?')[0];
    if (!['learn', 'settings/learn'].includes(route)) rememberOrigin(context);
    else if (context && !origin) rememberOrigin(context);
    go({topic: Core.topicFor(topic)}); return true;
  }
  function findTerm(id) { return Content.glossary.find(row => row.id === id) || Content.evidenceTerms.find(row => row.id === id); }
  function readHash() {
    const raw = location.hash.slice(1), route = raw.split('?')[0];
    if (!['settings/learn', 'learn'].includes(route)) { previousRoute = route; return; }
    if (!['settings/learn', 'learn'].includes(previousRoute) && !origin) rememberOrigin();
    if (raw !== lastLearningHash) message = '';
    lastLearningHash = raw;
    previousRoute = route;
    const params = new URLSearchParams(raw.includes('?') ? raw.slice(raw.indexOf('?') + 1) : '');
    section = Object.hasOwn(sections, params.get('section')) ? params.get('section') : 'home';
    tab = params.get('tab') === 'advanced' ? 'advanced' : 'basic';
    query = (params.get('q') || '').slice(0, 160); detailId = '';
    if (params.has('topic')) { topicId = Core.topicFor(params.get('topic')); section = 'themes'; detailId = topicId; }
    if (params.has('course') && Content.courses.some(row => row.id === params.get('course'))) { courseId = params.get('course'); section = 'courses'; detailId = courseId; }
    if (params.has('guide') && Content.guides.some(row => row.id === params.get('guide'))) { guideId = params.get('guide'); section = 'guide'; detailId = guideId; }
    if (params.has('case') && Content.cases.some(row => row.id === params.get('case'))) { caseId = params.get('case'); section = 'cases'; detailId = caseId; }
    if (params.has('term')) { const item = findTerm(params.get('term')); if (item) { termId = item.id; section = Content.glossary.includes(item) ? 'glossary' : 'evidence'; detailId = termId; } else { section = 'glossary'; message = '没有找到这个词条，可搜索词典或返回学习首页。'; } }
    if (params.has('lesson')) { const value = Number(params.get('lesson')); if (Number.isInteger(value) && value >= 1 && value <= 108) { chapterNumber = value; section = 'book'; detailId = String(value); } }
    render();
  }
  function go(params = {}, scroll = true) {
    flush(); const values = new URLSearchParams();
    if (tab === 'advanced' && params.tab === undefined) values.set('tab', 'advanced');
    for (const [key, value] of Object.entries(params)) if (value !== null && value !== undefined && value !== '') values.set(key, String(value));
    api.navigate('settings/learn' + (values.size ? '?' + values.toString() : ''));
    readHash(); if (scroll) window.scrollTo({top: 0, behavior: 'instant'});
  }
  function topicButton(id, label) { return '<button class="button" data-learning-topic="' + esc(id) + '">' + esc(label || Content.topics.find(row => row.id === id)?.title) + ' →</button>'; }
  function sourceMarkup(item) {
    const links = (item.sources || []).map(id => Content.sources[id]).filter(Boolean).map(row => '<a href="' + esc(row.href) + '" target="_blank" rel="noopener">' + esc(row.label) + '</a>');
    if (!links.length && !item.chapters?.length) return '';
    return '<details class="learning-sources"><summary>依据与解释范围</summary>' + (item.chapters?.length ? '<p>原著讲次 ' + item.chapters.map(number => '<button class="learning-inline-link" data-learning-chapter="' + number + '">' + number + '</button>').join('、') + '；2015整理本的作者正文与编者注解分开核对。</p>' : '') + (links.length ? '<p>' + links.join(' · ') + '</p>' : '') + '</details>';
  }
  function contextMarkup() {
    if (!origin) return '';
    const object = origin.object?.label || ({fractal: '分型', stroke: '笔', segment: '线段', center: '中枢', signal: '信号', divergence: '力度观察'}[origin.object?.kind]) || '';
    const basis=origin.structureScope==='primary_model'?origin.timeframe:'30m',model=period(basis)+'基准'+(origin.centerLevel?'以上'+origin.centerLevel+'层':'');
    return '<aside class="learning-context" aria-label="学习来源"><button class="learning-inline-link" data-learning-action="return" ' + (busy ? 'disabled' : '') + '>返回原图与位置 →</button><span>' + esc(origin.name || origin.instrument) + ' · ' + esc(model) + '</span><small>观察截至 ' + esc(stamp(origin.asOf)) + (object ? ' · 来源对象：' + esc(object) : '') + '</small></aside>';
  }
  function icon(name) {
    const paths = {guide: '<path d="M5 4h10l4 4v12H5zM15 4v5h4M8 12h8M8 16h6"/>', glossary: '<path d="M4 5h6c2 0 2 1 2 1s0-1 2-1h6v14h-6c-2 0-2 1-2 1s0-1-2-1H4zM12 6v14"/>', courses: '<path d="m3 8 9-4 9 4-9 4zM6 10v6c4 3 8 3 12 0v-6M21 8v8"/>', book: '<path d="M5 4h14v17H6a2 2 0 0 1 0-4h13M8 7h7M8 11h7"/>', reading: '<path d="M5 5h9v14H5zM14 8h5v13h-9M8 8h3M8 11h3"/>', cases: '<path d="M4 4v16h17M7 14l4-4 4 3 5-6M17 7h3v3"/>', records: '<path d="M7 4h10v17H5V4h2M8 2h8v5H8zM8 11h6M8 15h5"/>', themes: '<path d="m12 3 9 5-9 5-9-5zM3 12l9 5 9-5M3 16l9 5 9-5"/>', evidence: '<path d="M10 4h9v13h-9M5 8h9v13H5zM8 12h3M8 16h3"/>'};
    return '<svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">' + (paths[name] || paths.reading) + '</svg>';
  }
  function entry(id, title, description, count) {
    return '<button class="learning-entry" data-learning-section="' + id + '"><span class="learning-entry-icon">' + icon(id) + '</span><span class="learning-entry-copy"><strong>' + esc(title) + '</strong><span>' + esc(description) + '</span></span><span class="learning-entry-count">' + esc(count) + '</span><span class="learning-chevron" aria-hidden="true">›</span></button>';
  }
  function renderHome(body) {
    if (tab === 'advanced') {
      body.innerHTML = '<p class="learning-home-intro">按来源研读、在图上复核，保留自己的理解与疑问。</p><section class="learning-home-group"><h2>进一步理解</h2>' + entry('themes', '进阶主题', '把结构、时序、条件与复盘串起来', '9个主题') + entry('evidence', '图表证据术语', '读懂来源、形成状态与观察时点', Content.evidenceTerms.length + '个词') + '</section><section class="learning-home-group"><h2>研读与练习</h2>' + entry('reading', '原著与阅读路径', '区分作者正文、整理注解与工程选择', Content.readingPaths.length + '条路径') + entry('cases', '图上案例', '用明确标注的合成输入逐步核对', Content.cases.length + '组') + '</section><section class="learning-home-group"><h2>我的记录</h2>' + entry('records', '学习记录与备份', '进度、主题笔记和案例自评', '本机') + '</section>'; return;
    }
    body.innerHTML = '<p class="learning-home-intro">从认识工作台开始，逐步读懂市场与缠论。</p><section class="learning-home-group"><h2>认识工作台</h2>' + entry('guide', '新手入门', '先熟悉操作，再理解每一层证据', Content.guides.length + '篇') + entry('glossary', '名词小词典', '市场、财务与结构概念，随时查一查', Content.glossary.length + '个词') + '</section><section class="learning-home-group"><h2>学缠论</h2>' + entry('courses', '缠论入门', '从包含、分型到中枢与三类点', Content.courses.length + '篇') + entry('book', '缠中说禅108课', '真实讲次目录与逐讲独立导读', Book?.chapters.length ? Book.chapters.length + '课' : '待加载') + '</section><section class="learning-home-group"><h2>延伸阅读</h2>' + entry('reading', '缠论书籍与阅读路径', '带着问题研读，分清版本与解释边界', Content.readingPaths.length + '条路径') + entry('cases', '图上案例', '回到图里，用完整前缀观察结构', Content.cases.length + '组') + '</section><button class="learning-home-records" data-learning-section="records">学习记录与备份 <span aria-hidden="true">›</span></button>';
  }
  function currentItem() {
    if (!detailId) return null;
    if (section === 'themes') return Content.topics.find(row => row.id === topicId);
    if (section === 'courses') return Content.courses.find(row => row.id === courseId);
    if (section === 'guide') return Content.guides.find(row => row.id === guideId);
    if (section === 'glossary' || section === 'evidence') return findTerm(termId);
    if (section === 'cases') return Content.cases.find(row => row.id === caseId);
    return section === 'book' ? Book?.get(chapterNumber) : null;
  }
  function render() {
    if (!host) return;
    host.classList.add('chan-learning');
    const item = currentItem(), home = section === 'home', searchable = !home && !detailId && !['reading', 'records'].includes(section);
    const header = home ? '<header class="learning-page-heading"><h1>学习</h1></header><nav class="learning-level-tabs" aria-label="学习层次"><button data-learning-tab="basic" ' + (tab === 'basic' ? 'aria-current="page"' : '') + '>基础学习</button><button data-learning-tab="advanced" ' + (tab === 'advanced' ? 'aria-current="page"' : '') + '>进阶研读</button></nav>' : '<button class="learning-back" data-learning-action="' + (detailId ? 'directory' : 'home') + '">‹ ' + esc(detailId ? '返回' + sections[section] : '学习') + '</button><header class="learning-page-heading learning-subpage-heading"><h1' + (section === 'book' && detailId ? ' id="chanBookTitle"' : '') + ' tabindex="-1">' + esc(item?.title || sections[section]) + '</h1>' + (!detailId ? '<p>' + esc(section === 'glossary' ? '每个词都有定义、例子与解释边界。' : section === 'book' ? '按真实讲次研读；本站提供独立导读，不托管原书全文。' : section === 'evidence' ? '工作台原有专用词条，帮助核对图上的证据。' : '选择一项，继续阅读。') + '</p>' : '') + '</header>';
    host.innerHTML = header + (detailId ? contextMarkup() : '') + (searchable ? '<div class="learning-search-row"><label for="chanLearningQuery"><span class="learning-search-label">' + (section === 'book' ? '搜索讲次、标题或导读概念' : '搜索当前分组') + '</span><input id="chanLearningQuery" type="search" maxlength="160" placeholder="' + (section === 'book' ? '讲次、标题或概念' : section === 'glossary' ? '搜索名称、缩写或概念' : '搜索概念、问题或操作') + '" value="' + esc(query) + '"></label></div>' : '') + '<div id="chanLearningBody"></div><p id="chanLearningStatus" class="learning-status" role="status" aria-live="polite"></p><input id="chanLearningFile" type="file" accept=".json,application/json" hidden>';
    renderBody(); updateStatus();
  }
  function directoryRow(data, number, attribute, value, description) {
    return '<button class="learning-directory-row" ' + attribute + '="' + esc(value) + '">' + (number ? '<span class="learning-row-number">' + esc(number) + '</span>' : '') + '<span class="learning-row-copy"><strong>' + esc(data.title) + '</strong>' + (description ? '<span>' + esc(description) + '</span>' : '') + '</span><span class="learning-chevron" aria-hidden="true">›</span></button>';
  }
  function renderDirectory(body, rows) {
    if (!rows.length) { body.innerHTML = '<div class="product-empty"><h2>' + (section === 'book' ? '没有匹配的讲次' : '没有匹配内容') + '</h2><p>调整搜索词，或返回当前目录。</p><button class="button" data-learning-action="clearQuery">清空搜索</button></div>'; return; }
    if (section === 'glossary' || section === 'evidence') {
      const groups = [...new Set(rows.map(row => row.group))];
      body.innerHTML = '<p class="learning-result-count">' + rows.length + ' / ' + (section === 'glossary' ? Content.glossary.length : Content.evidenceTerms.length) + ' 个词</p><div class="learning-dictionary-list" id="chanLearningGlossary">' + groups.map(group => '<section class="learning-directory-group"><h2>' + esc(group) + '</h2><div class="learning-directory-card">' + rows.filter(row => row.group === group).map(row => directoryRow(row, '', 'data-learning-term', row.id, row.definition)).join('') + '</div></section>').join('') + '</div>'; return;
    }
    const all = section === 'book' ? Book?.chapters || [] : Core.search(section, '');
    const attr = {guide: 'data-learning-guide', courses: 'data-learning-course', themes: 'data-learning-topic', cases: 'data-learning-case', book: 'data-learning-chapter'}[section];
    body.innerHTML = '<p class="learning-result-count">' + rows.length + ' / ' + all.length + (section === 'book' ? ' 讲' : section === 'cases' ? ' 组' : ' 篇') + '</p>' + (section === 'book' ? '<p class="learning-catalogue-scope">' + esc(Book?.edition.title || '') + ' · 独立导读</p>' : '') + '<nav class="learning-directory-card" id="' + (section === 'book' ? 'chanBookChapterList' : 'chanLearningTopicList') + '" aria-label="' + esc(sections[section]) + '目录">' + rows.map(row => {
      const index = all.indexOf(row), done = section === 'themes' && learning.completed[row.id];
      return directoryRow(row, done ? '✓' : String(row.number || index + 1).padStart(2, '0'), attr, row.number || row.id, row.text || row.intro || row.goal || (section === 'book' ? '' : ''));
    }).join('') + '</nav>';
  }
  function renderBody() {
    const body = host.querySelector('#chanLearningBody'); if (!body) return;
    if (section === 'home') return renderHome(body);
    if (section === 'book' && !Book) return renderBook(body, null);
    if (section === 'records') return renderRecords(body);
    if (section === 'reading') { body.innerHTML = '<div class="learning-reading-paths">' + Content.readingPaths.map(row => '<article class="learning-reading-card"><h2>' + esc(row.title) + '</h2><p>' + esc(row.text) + '</p><button class="button" data-learning-section="' + row.section + '">' + esc(row.action) + ' →</button></article>').join('') + '</div><p class="learning-content-note">本站文字为独立组织的学习说明，未复制竞品课程正文或插图。阅读路径不包含付费课程、购买或荐股服务。</p>'; return; }
    if (!detailId) return renderDirectory(body, Core.search(section, query));
    const item = currentItem();
    if (!item) { body.innerHTML = '<div class="product-empty"><h2>内容暂不可用</h2><button class="button" data-learning-action="directory">返回目录</button></div>'; return; }
    if (section === 'guide') {
      body.innerHTML = '<article class="learning-article learning-guide-detail"><p class="learning-intro">' + esc(item.text) + '</p><h2>可以这样开始</h2><ol>' + item.steps.map(text => '<li>' + esc(text) + '</li>').join('') + '</ol><div class="learning-actions">' + topicButton(item.topic, '继续理解对应概念') + '</div>' + sourceMarkup(item) + '<p class="learning-content-note">操作说明以当前实际可用的入口与数据为准；没有接入的数据或功能保留缺口。</p></article>'; return;
    }
    if (section === 'themes' || section === 'courses') return renderTopic(body, item);
    if (section === 'glossary' || section === 'evidence') {
      body.innerHTML = '<article class="learning-article learning-term-detail" id="learning-term-' + esc(item.id) + '"><p class="learning-term-definition">' + esc(item.definition) + '</p><section class="learning-example"><h2>举个例子</h2><p>' + esc(item.example) + '</p></section><section class="learning-not-means"><h2>它不代表</h2><p>' + esc(item.boundary) + '</p></section>' + (item.topic ? '<div class="learning-actions">' + topicButton(item.topic, '学习对应主题') + '</div>' : '') + sourceMarkup(item) + '<p class="learning-content-note">这里只解释概念。示意例子不代表真实行情或公司的数据；收录术语不表示本站已接入相应指标、财务评分或第三方算法。</p></article>'; return;
    }
    if (section === 'cases') return renderCase(body, item);
    renderBook(body, item);
  }
  function recordMarkup(id) {
    const note = learning.notes[id];
    return '<section class="learning-record" aria-label="我的学习记录"><div class="learning-record-heading"><h2>我的学习记录</h2><label><input id="productTopicCompleted" data-record-topic="' + esc(id) + '" type="checkbox" ' + (learning.completed[id] ? 'checked' : '') + '> 已学此主题</label></div><label for="productLearningNote">概念理解与待核问题</label><textarea id="productLearningNote" rows="5" maxlength="4000" data-learning-note="' + esc(id) + '" placeholder="写下自己的理解、证据和疑问。">' + esc(note?.text || '') + '</textarea><p class="learning-note-status" id="productLearningSaveStatus">' + (note?.updated_at ? '最近保存 ' + esc(stamp(note.updated_at)) : '输入后自动保存在本浏览器。') + '</p><button class="learning-inline-link" data-learning-section="records">管理学习记录与备份 →</button></section>';
  }
  function renderTopic(body, item) {
    const id = item.recordTopic || item.id;
    body.innerHTML = '<article class="learning-article learning-lesson" id="productLesson"><p class="learning-intro">' + esc(item.intro) + '</p>' + item.paragraphs.map(text => '<p>' + esc(text) + '</p>').join('') + '<section class="learning-not-means"><h2>解释边界</h2><p>' + esc(item.boundary) + '</p></section><h2>图上观察清单</h2><ul>' + item.checks.map(text => '<li>' + esc(text) + '</li>').join('') + '</ul><div class="learning-actions">' + (origin ? '<button class="button" data-learning-action="return">在原图核对 →</button>' : '<button class="button" data-learning-action="current">到当前图核对 →</button>') + '<button class="button" data-learning-case="' + item.caseId + '">对应合成案例 →</button></div>' + sourceMarkup(item) + (item.id === 'macd' ? '<p class="learning-content-note">本篇与“力度与背驰观察”共用学习记录，已有主题笔记保留。</p>' : '') + recordMarkup(id) + '</article>';
  }
  function renderCase(body, item) {
    const review = learning.reviews[caseId] || {checks: [], text: ''};
    const loaded = !!workbench?.context?.()?.datasets?.some(row => row.id === item.datasetId && row.synthetic === true), ready = loaded || typeof workbench?.openTeachingCase === 'function';
    body.innerHTML = '<article class="learning-article learning-lesson"><span class="learning-data-badge">合成教学数据</span><p class="learning-intro">' + esc(item.goal) + '</p><p>打开后由当前自有引擎按实际完整前缀计算。没有预填的买卖点答案；未检出、未形成、不可比和缺口都保留。</p><div class="learning-actions"><button class="button primary" data-learning-action="loadCase" ' + (busy || !ready ? 'disabled' : '') + '>打开合成案例 →</button><button class="button" data-learning-action="replayCase" ' + (busy || !ready ? 'disabled' : '') + '>从较早前缀练习 →</button></div>' + (ready && !loaded ? '<p class="product-muted">将按需载入内置合成案例，已有证券和笔记保留。</p>' : '') + (!ready ? '<p class="learning-warning">案例数据尚未载入或已从工作区移除。可在数据管理中恢复内置示例；不会改用不明来源数据。</p><a class="button" href="#project">前往数据管理</a>' : '') + '<div class="learning-related">' + item.topics.map(id => topicButton(id)).join('') + '</div><section class="learning-record"><h2>个人观察清单</h2><p>勾选代表自己完成了核对，不是系统判分或算法认证。</p>' + item.checks.map((text, i) => '<label class="learning-review-check"><input type="checkbox" data-learning-review="' + i + '" ' + (review.checks.includes(i) ? 'checked' : '') + '> <span>' + esc(text) + '</span></label>').join('') + '<label for="chanLearningReview">观察与复盘笔记</label><textarea id="chanLearningReview" rows="5" maxlength="4000" data-learning-case-note="' + caseId + '" placeholder="记录观察时点、证据与尚缺条件。">' + esc(review.text) + '</textarea><p class="learning-note-status" id="productLearningSaveStatus">' + (review.updated_at ? '最近保存 ' + esc(stamp(review.updated_at)) : '输入后自动保存在本浏览器。') + '</p><button class="learning-inline-link" data-learning-section="records">管理学习记录与备份 →</button></section></article>';
  }
  function renderBook(body, item) {
    if (!Book) { body.innerHTML = '<div class="product-empty"><h2>章节目录尚未加载</h2><p>请刷新页面后重试。没有加载的导读不以空白章节代替。</p></div>'; return; }
    const rows = Core.search('book', query), list = rows.some(row => row.number === item.number) ? rows : Book.chapters;
    const source = item.source, index = list.findIndex(row => row.number === item.number), previous = list[index - 1], next = list[index + 1];
    const linkedCases = Content.cases.filter(row => row.topics.some(id => item.topics.includes(id)));
    body.innerHTML = '<article class="learning-article learning-book-detail" aria-labelledby="chanBookTitle"><p class="learning-catalogue-scope">第 ' + item.number + ' 讲 · 整理本来源标题</p><p class="learning-book-attribution">独立导读 · 本站改写的阅读提示，非原著逐字正文</p><p class="learning-book-summary">' + esc(item.summary) + '</p><section class="learning-not-means"><h2>本讲边界与争议</h2><p>' + esc(item.boundary) + '</p></section>' + (item.topics.length ? '<h2>在图上继续核对</h2><p>以下练习使用本站合成数据，不是原著历史示例的精确转录。</p><div class="learning-related">' + item.topics.map(id => topicButton(id)).join('') + '</div><div class="learning-related">' + linkedCases.map(row => '<button class="button" data-learning-case="' + row.id + '">' + esc(row.title) + ' · 合成案例 →</button>').join('') + '</div>' : '<p class="learning-content-note">本讲侧重历史叙事或资源约束，当前不映射为计算算子或预设信号案例。可用观察笔记区分事实、自述与推断。</p>') + '<details class="learning-sources learning-book-source"><summary>本讲来源定位与解释范围</summary><dl><dt>版本与归属</dt><dd>' + esc(Book.edition.edition) + '；作者归属正文与编者补充分开记录。</dd><dt>章节</dt><dd>' + esc(source.section) + ' · ' + esc(source.heading) + '</dd><dt>正文定位</dt><dd>' + source.authorEvidence.map(row => esc(row.location) + ' · 字符 ' + row.start + '—' + row.end).join('<br>') + '</dd><dt>章节文本范围</dt><dd>校对登记文本字符 ' + source.textRange[0] + '—' + source.textRange[1] + '；这些是文本位置，不是书页。</dd><dt>原件 EPUB SHA-256</dt><dd>' + esc(Book.edition.originalEpubSha256) + '</dd><dt>登记文本 SHA-256</dt><dd>' + esc(Book.edition.registeredTextSha256) + '</dd><dt>本讲知识卡 SHA-256</dt><dd>' + esc(source.knowledgeCardSha256) + '</dd></dl><p>' + esc(Book.edition.sourceAttribution) + '</p><p>未认证原博客逐字一致，未附原书正文或图片；知识卡核对不表示完成任意行情的唯一划分或收益证明。</p></details><div class="learning-book-pagination"><button class="button" data-learning-chapter="' + (previous?.number || item.number) + '" ' + (!previous ? 'disabled' : '') + '>← 上一讲</button><button class="button" data-learning-chapter="' + (next?.number || item.number) + '" ' + (!next ? 'disabled' : '') + '>下一讲 →</button></div></article>';
  }
  function renderRecords(body) {
    const count = Content.topics.filter(row => learning.completed[row.id]).length;
    const notes = Content.topics.filter(row => learning.notes[row.id]?.text || learning.completed[row.id]);
    body.innerHTML = '<section class="learning-records-panel"><p class="learning-records-progress" id="productLearningProgress">主题已学 ' + count + ' / 9</p><p>主题笔记、学习进度与案例自评仅保存在当前浏览器。这里的单独备份不含行情、图表笔记、自选或显示偏好；完整工作区请到<a href="#project">数据与备份</a>。</p><div class="learning-backup-actions"><button class="button" data-learning-action="export">导出学习记录</button><button class="button" data-learning-action="import">恢复学习记录</button></div></section><section class="learning-directory-group"><h2>我的主题笔记</h2>' + (notes.length ? '<div class="learning-directory-card">' + notes.map(row => directoryRow(row, learning.completed[row.id] ? '✓' : '', 'data-learning-topic', row.id, learning.notes[row.id]?.text || '已标记学习，尚未填写笔记。')).join('') + '</div>' : '<div class="learning-empty-records"><p>还没有记录。打开一篇主题后，可以写下自己的理解和待核问题。</p><button class="button" data-learning-section="themes">打开主题目录 →</button></div>') + '</section><p class="learning-content-note">勾选进度是个人自评，不表示已通过原著理论、算法准确率或实盘表现认证。</p>';
  }
  function selectSection(value) { if (Object.hasOwn(sections, value)) go({section: value}); }
  function noteChanged(input) {
    const now = new Date().toISOString();
    if (input.dataset.learningNote) learning.notes[input.dataset.learningNote] = {text: input.value, updated_at: now};
    else if (input.dataset.learningCaseNote) { const id = input.dataset.learningCaseNote, prior = learning.reviews[id] || {checks: []}; learning.reviews[id] = {...prior, text: input.value, updated_at: now}; }
    const status = host.querySelector('#productLearningSaveStatus'); if (status) status.textContent = '正在保存…';
    clearTimeout(saveTimer); saveTimer = setTimeout(() => { saveTimer = null; const saved = persist(learning); if (status?.isConnected) status.textContent = saved ? '已保存在当前浏览器。' : warning; }, 300);
  }
  function flush() { clearTimeout(saveTimer); if (saveTimer) { saveTimer = null; persist(learning); } }
  function waitFor(predicate, timeout = 15000) {
    if (predicate()) return Promise.resolve();
    return new Promise((resolve, reject) => {
      const end = () => { clearTimeout(timer); window.removeEventListener('chan-workbench-context', check); };
      const check = () => { const context = workbench.context(); if (context?.error) { end(); reject(new Error('当前计算未完成：' + context.error)); } else if (predicate()) { end(); resolve(); } };
      const timer = setTimeout(() => { end(); reject(new Error('图表仍在准备。原图位置已保留，可稍后再返回。')); }, timeout);
      window.addEventListener('chan-workbench-context', check); check();
    });
  }
  async function returnToOrigin() {
    if (!origin) throw new Error('尚未保存来源图表，请从图上对象进入对应主题。');
    const saved = origin, context = workbench.context();
    if (!context?.datasets?.some(row => row.id === saved.datasetId)) throw new Error('原数据已移除，无法恢复其图表位置。');
    if (context.dataset.id !== saved.datasetId) workbench.selectDataset(saved.datasetId);
    if((workbench.context().structureScope||'base30m')!==(saved.structureScope||'base30m'))workbench.setStructureScope(saved.structureScope||'base30m');
    if(workbench.restoreObservation)workbench.restoreObservation(saved.clock,saved.asOf,saved.replayOpen);else if (workbench.context().step?.as_of !== saved.asOf) workbench.seekReplay(saved.asOf);
    if (workbench.context().centerLevel !== saved.centerLevel) workbench.setCenterLevel(saved.centerLevel);
    await waitFor(() => { const value = workbench.context(); return value?.dataset?.id === saved.datasetId && value.step?.as_of === saved.asOf && value.centerLevel === saved.centerLevel && !!value.snapshot && !value.loading; });
    if (!Core.returnMatches(saved, workbench.context())) throw new Error('原数据或计算输入已经变化，已停止恢复旧的选择与视窗。请重新核对当前图。');
    workbench.restoreViewport(saved.viewport); api.navigate('workbench');
    origin = null;
    requestAnimationFrame(() => requestAnimationFrame(() => {
      window.scrollTo({top: saved.scrollY, behavior: 'instant'});
      window.dispatchEvent(new CustomEvent('chan-learning-return', {detail: {object: saved.object, datasetId: saved.datasetId, asOf: saved.asOf, inputSha: saved.inputSha}}));
    }));
    notify('已恢复原证券、周期、观察时点与视窗。');
  }
  async function loadCase(replay) {
    const item = Content.cases.find(row => row.id === caseId), current = workbench.context();
    if(!origin)rememberOrigin();
    let dataset = current?.datasets?.find(row => row.id === item.datasetId && row.synthetic === true);
    if(!dataset&&workbench.openTeachingCase){await workbench.openTeachingCase(item.datasetId);dataset=workbench.context()?.datasets?.find(row=>row.id===item.datasetId&&row.synthetic===true);}
    if (!dataset) throw new Error('内置合成案例尚未载入，请在数据管理核对示例。');
    if (!origin && !['learn', 'settings/learn'].includes(location.hash.slice(1).split('?')[0])) rememberOrigin();
    workbench.selectDataset(dataset.id);
    if (replay) {
      // Choose a real closed observation from the existing plan, never an answer.
      const plan = window.ChanCore?.observationPlan?.(dataset);
      if (!plan || plan.blocked || !plan.steps?.length) throw new Error('该案例没有可用的完整前缀回放计划。');
      workbench.seekReplay(plan.steps[Math.min(plan.steps.length - 1, Math.max(0, Math.floor(plan.steps.length * 0.35)))].as_of);
    }
    api.navigate('workbench');
    notify('已打开合成教学案例' + (replay ? '的较早完整前缀。先记录，再逐步推进。' : '。请以实际计算证据核对。'));
  }
  function exportRecords() {
    flush();
    const value = {format: 'chanlun.learning', version: 2, learning: exportState()};
    const blob = new Blob([JSON.stringify(value, null, 2)], {type: 'application/json'}), url = URL.createObjectURL(blob), link = document.createElement('a');
    link.href = url; link.download = 'chanlun-learning-' + new Date().toISOString().slice(0, 10) + '.json'; document.body.append(link); link.click(); link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000); notify('学习记录下载已发起；范围为进度、笔记与案例自评。');
  }
  async function readFile(file) {
    if (!file) return;
    if (file.size > 300000) throw new Error('学习备份过大，请选择有效的学习记录文件。');
    let value; try { value = JSON.parse(await file.text()); } catch { throw new Error('文件不是有效JSON，原记录保持不变。'); }
    if (value?.format === 'chanlun.learning') {
      if (value.version !== 2 || Object.keys(value).some(key => !['format', 'version', 'learning'].includes(key))) throw new Error('学习备份版本或字段无效，原记录保持不变。');
      value = value.learning;
    }
    importState(value); notify('学习记录已校验并恢复。原图数据未改变。');
  }
  async function act(action) {
    flush();
    if (action === 'home') return go(tab === 'advanced' ? {tab: 'advanced'} : {});
    if (action === 'directory') return go({section, q: query});
    if (action === 'export') return exportRecords();
    if (action === 'import') return host.querySelector('#chanLearningFile').click();
    if (action === 'clearQuery') { query = ''; return render(); }
    if (action === 'current') return api.navigate('workbench');
    if (!['return', 'loadCase', 'replayCase'].includes(action)) return;
    busy = true; render();
    try { if (action === 'return') await returnToOrigin(); else await loadCase(action === 'replayCase'); }
    finally { busy = false; render(); }
  }
  function bind() {
    host.addEventListener('click', event => {
      const button = event.target.closest('[data-learning-section],[data-learning-topic],[data-learning-case],[data-learning-action],[data-learning-chapter],[data-learning-tab],[data-learning-guide],[data-learning-term],[data-learning-course]');
      if (!button || !host.contains(button) || button.disabled) return;
      flush();
      if (button.dataset.learningTab) return go({tab: button.dataset.learningTab});
      if (button.dataset.learningSection) return selectSection(button.dataset.learningSection);
      if (button.dataset.learningGuide) return go({guide: button.dataset.learningGuide, q: query});
      if (button.dataset.learningCourse) return go({course: button.dataset.learningCourse, q: query});
      if (button.dataset.learningTerm) return go({term: button.dataset.learningTerm, q: query});
      if (button.dataset.learningTopic) return go({topic: Core.topicFor(button.dataset.learningTopic), q: section === 'themes' ? query : ''});
      if (button.dataset.learningCase) return go({case: button.dataset.learningCase, q: section === 'cases' ? query : ''});
      if (button.dataset.learningChapter) { go({lesson: Number(button.dataset.learningChapter), q: section === 'book' ? query : ''}); setTimeout(() => host.querySelector('#chanBookTitle')?.focus({preventScroll: true}), 0); return; }
      act(button.dataset.learningAction).catch(error => { warning = ''; notify(error?.message || '操作未完成，请重试。'); });
    });
    host.addEventListener('input', event => {
      const input = event.target;
      if (input.id === 'chanLearningQuery') {
        query = input.value.slice(0, 160);
        // Replace the list's URL in place so native browser Back restores its
        // filter; typing must not add one history entry per character.
        if (window.history?.replaceState) {
          const raw = location.hash.slice(1), params = new URLSearchParams(raw.split('?')[1] || '');
          if (query) params.set('q', query); else params.delete('q');
          window.history.replaceState(null, '', '#' + raw.split('?')[0] + (params.size ? '?' + params.toString() : ''));
        }
        renderBody();
      }
      else if (input.matches('[data-learning-note],[data-learning-case-note]')) noteChanged(input);
    });
    host.addEventListener('change', event => {
      const input = event.target;
      if (input.id === 'productTopicCompleted') { const id = input.dataset.recordTopic || topicId; if (input.checked) learning.completed[id] = new Date().toISOString(); else delete learning.completed[id]; persist(learning); render(); }
      else if (input.hasAttribute('data-learning-review')) {
        const prior = learning.reviews[caseId] || {checks: [], text: ''}, index = Number(input.dataset.learningReview);
        const checks = new Set(prior.checks); if (input.checked) checks.add(index); else checks.delete(index);
        learning.reviews[caseId] = {...prior, checks: [...checks], updated_at: new Date().toISOString()}; persist(learning);
      } else if (input.id === 'chanLearningFile') readFile(input.files?.[0]).catch(error => notify(error.message)).finally(() => { input.value = ''; });
    });
    window.addEventListener('hashchange', () => { flush(); readHash(); });
    window.addEventListener('pagehide', flush);
    window.addEventListener('chan-account-locked', flush);
  }
  function mount(options = {}) {
    if (!Content || !Core) throw new Error('学习模块依赖尚未加载。');
    api = options.api || window.ChanApp; workbench = window.ChanWorkbench;
    host = document.getElementById('view-learn');
    if (!api?.navigate || !host || (accountMode && !window.ChanAccount?.workspaceName)) return false;
    if (mounted) return true;
    mounted = true; readState(); bind(); previousRoute = location.hash.slice(1).split('?')[0]; readHash(); render();
    if (api.subscribe) unsubscribe = api.subscribe(() => {
      const next = (workbench?.context?.()?.datasets || []).filter(row => row.synthetic === true).map(row => row.id).sort().join('|');
      if (next === availability) return;
      availability = next;
      if (!busy && section === 'cases' && host.classList.contains('active')) renderBody();
    });
    return true;
  }
  window.ChanLearning = Object.freeze({mount, open, exportState, validateState: value => Core.validateState(value), importState});
})();
