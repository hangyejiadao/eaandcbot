# -*- coding: utf-8 -*-
"""OpenOrdersNext.exe 入口：冻结运行时先 freeze_support，再进应用 main。"""
import multiprocessing

if __name__ == "__main__":
    multiprocessing.freeze_support()
    from openorders.web.app import main

    main()
