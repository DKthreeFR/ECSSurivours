using System.ComponentModel;
using UnityEngine;

// View 的公共基类：绑定 ViewModel、监听状态变化并刷新视觉表现。
//
// View 是 Unity 场景中的 MonoBehaviour，只负责：
// 1. 把 ViewModel 的数据显示到 Text、Image、Button 等控件；
// 2. 把用户点击转换成 ViewModel 的方法调用。
//
// 具体 View 不应在这里直接读取 ECS，否则 View 又会重新承担 Model 和业务逻辑。
public abstract class UiViewBase<TViewModel> : MonoBehaviour
    where TViewModel : UiViewModelBase
{
    // 子类通过这个属性读取已经绑定的 ViewModel。
    protected TViewModel ViewModel { get; private set; }

    // 给 View 绑定一个 ViewModel。
    // 重复绑定时先解绑旧对象，避免一个 View 同时监听多个 ViewModel。
    public void Bind(TViewModel viewModel)
    {
        Unbind();
        ViewModel = viewModel;
        if (ViewModel == null)
        {
            return;
        }

        // 订阅属性变化。ViewModel 更新时会自动触发 RefreshView。
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        // 子类可以在这里注册按钮事件或初始化动态控件。
        OnBind(ViewModel);
        // 绑定完成后立即刷新一次，避免等待下一次属性变化。
        RefreshView();
    }

    // 解除当前绑定，通常在重新绑定或 View 销毁时调用。
    public void Unbind()
    {
        if (ViewModel == null)
        {
            return;
        }

        // 取消事件订阅，避免 View 被销毁后仍被 ViewModel 调用。
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        OnUnbind(ViewModel);
        ViewModel = null;
    }

    // 子类可选的绑定生命周期钩子。
    protected virtual void OnBind(TViewModel viewModel)
    {
    }

    // 子类可选的解绑生命周期钩子。
    protected virtual void OnUnbind(TViewModel viewModel)
    {
    }

    // 默认策略是属性变化后刷新整个 View。
    // 后续如果需要性能优化，子类可以根据 args.PropertyName 只刷新局部控件。
    protected virtual void OnViewModelPropertyChanged(
        object sender,
        PropertyChangedEventArgs args)
    {
        RefreshView();
    }

    // 子类必须实现具体的视觉刷新逻辑。
    protected abstract void RefreshView();

    // Unity 销毁 View 时自动解除 ViewModel 事件订阅。
    protected virtual void OnDestroy()
    {
        Unbind();
    }
}
