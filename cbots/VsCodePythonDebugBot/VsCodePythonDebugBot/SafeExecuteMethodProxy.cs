using System;
using System.Linq;
using Python.Runtime;

namespace cAlgo.Robots;

/// <summary>
/// 安全封装对 Python 对象可选方法的调用；方法不存在时执行空操作。
/// </summary>
internal class SafeExecuteMethodProxy
{
    private readonly Action<object[]> _invokeAction;

    /// <summary>
    /// 检查目标 Python 对象是否包含指定方法，并生成对应调用委托。
    /// </summary>
    /// <param name="objectInstance">目标 Python 实例对象。</param>
    /// <param name="methodName">待绑定的 Python 方法名。</param>
    public SafeExecuteMethodProxy(PyObject objectInstance, string methodName)
    {
        if (objectInstance.HasAttr(methodName))
        {
            var methodAttribute = objectInstance.GetAttr(methodName);
            _invokeAction = args => methodAttribute.Invoke(args.Select(arg => arg.ToPython()).ToArray());
        }
        else
        {
            _invokeAction = _ => { };
        }
    }

    /// <summary>
    /// 转发参数并调用已绑定的 Python 方法。
    /// </summary>
    /// <param name="args">传递给 Python 方法的参数列表。</param>
    public void Invoke(params object[] args)
    {
        _invokeAction(args);
    }
}
