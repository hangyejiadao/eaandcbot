namespace cAlgo.Robots;

/// <summary>
/// 提供嵌入式 Python 内存模块加载器脚本，并为每个内嵌模块绑定真实源码路径以支持 VS Code 断点调试。
/// </summary>
public static class PythonHooks
{
    public const string InMemoryModuleLoaderPythonCode = @"
import sys
import importlib.abc
import importlib.util

ENABLE_INMEMORY_IMPORT_LOGGING = False

def log(msg):
    if ENABLE_INMEMORY_IMPORT_LOGGING:
        print(msg)

class InMemoryModuleLoader(importlib.abc.Loader):
    def __init__(self, module_code_map, module_file_map):
        self.module_code_map = module_code_map
        self.module_file_map = module_file_map

    def create_module(self, spec):
        return None

    def exec_module(self, module):
        code = self.module_code_map.get(module.__name__)
        file_path = self.module_file_map.get(module.__name__, module.__name__ + '.py')
        module.__file__ = file_path
        compiled = compile(code, file_path, 'exec')
        exec(compiled, module.__dict__)

class InMemoryModuleFinder(importlib.abc.MetaPathFinder):
    def __init__(self, module_code_map, module_file_map):
        self.module_code_map = module_code_map
        self.module_file_map = module_file_map

    def find_spec(self, fullname, path, target=None):
        if fullname in self.module_code_map:
            log(f'[InMemoryLoader] Loaded module: {fullname}')
            loader = InMemoryModuleLoader(self.module_code_map, self.module_file_map)
            file_path = self.module_file_map.get(fullname)
            return importlib.util.spec_from_loader(fullname, loader, origin=file_path)
        return None

def install_inmemory_importer(module_map, file_map, enable_logging=False):
    global ENABLE_INMEMORY_IMPORT_LOGGING
    ENABLE_INMEMORY_IMPORT_LOGGING = enable_logging
    # 清理同名旧导入器，避免重复重启后 sys.meta_path 堆积。
    sys.meta_path[:] = [f for f in sys.meta_path if f.__class__.__name__ != 'InMemoryModuleFinder']
    finder = InMemoryModuleFinder(module_map, file_map)
    sys.meta_path.insert(0, finder)
";
}
