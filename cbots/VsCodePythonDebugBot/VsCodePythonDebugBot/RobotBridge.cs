using Python.Runtime;

namespace cAlgo.Robots;

/// <summary>
/// 桥接 cTrader Robot 生命周期回调与 Python 策略实例方法。
/// </summary>
internal class RobotBridge
{
    private readonly SafeExecuteMethodProxy _onStartProxy;
    private readonly SafeExecuteMethodProxy _onTickProxy;
    private readonly SafeExecuteMethodProxy _onStopProxy;
    private readonly SafeExecuteMethodProxy _onBarProxy;
    private readonly SafeExecuteMethodProxy _onBarClosedProxy;

    /// <summary>
    /// 为目标 Python 策略对象绑定标准生命周期回调代理。
    /// </summary>
    /// <param name="objectInstance">已实例化的 Python 策略对象。</param>
    internal RobotBridge(PyObject objectInstance)
    {
        _onStartProxy = new SafeExecuteMethodProxy(objectInstance, "on_start");
        _onTickProxy = new SafeExecuteMethodProxy(objectInstance, "on_tick");
        _onStopProxy = new SafeExecuteMethodProxy(objectInstance, "on_stop");
        _onBarProxy = new SafeExecuteMethodProxy(objectInstance, "on_bar");
        _onBarClosedProxy = new SafeExecuteMethodProxy(objectInstance, "on_bar_closed");
    }

    /// <summary>
    /// 调用 Python 策略实例的 on_start 方法。
    /// </summary>
    internal void OnStart()
    {
        _onStartProxy.Invoke();
    }

    /// <summary>
    /// 调用 Python 策略实例的 on_tick 方法。
    /// </summary>
    internal void OnTick()
    {
        _onTickProxy.Invoke();
    }

    /// <summary>
    /// 调用 Python 策略实例的 on_stop 方法。
    /// </summary>
    internal void OnStop()
    {
        _onStopProxy.Invoke();
    }

    /// <summary>
    /// 调用 Python 策略实例的 on_bar 方法。
    /// </summary>
    internal void OnBar()
    {
        _onBarProxy.Invoke();
    }

    /// <summary>
    /// 调用 Python 策略实例的 on_bar_closed 方法。
    /// </summary>
    internal void OnBarClosed()
    {
        _onBarClosedProxy.Invoke();
    }
}
