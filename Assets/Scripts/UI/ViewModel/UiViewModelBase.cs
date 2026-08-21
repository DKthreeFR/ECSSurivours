using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

// 所有 UI ViewModel 的最小公共能力：可观察属性和可见状态。
//
// ViewModel 可以理解成“给 UI 使用的数据对象”。它不负责画界面，
// 也不应该直接查询 ECS。后续由 Bridge 把 ECS 数据转换成 ViewModel，
// 再由 View 监听这里的属性变化并刷新文本、图片和按钮。
//
// 这个基类不引用 Unity、EntityManager 或具体的 MonoBehaviour，
// 因此它的状态逻辑可以脱离场景进行测试。
public abstract class UiViewModelBase : INotifyPropertyChanged, IDisposable
{
    // 是否允许对应的 View 显示。View 可以把它映射为 GameObject.SetActive。
    private bool isVisible;

    // 私有 setter 表示：显示状态只能由 ViewModel 自己通过 Show/Hide 修改。
    public bool IsVisible
    {
        get => isVisible;
        private set => SetProperty(ref isVisible, value);
    }

    // 当任意可观察属性发生变化时触发，UiViewBase 会订阅这个事件。
    public event PropertyChangedEventHandler PropertyChanged;

    // 请求显示 ViewModel 对应的界面。
    public void Show()
    {
        IsVisible = true;
    }

    // 请求隐藏 ViewModel 对应的界面。
    public void Hide()
    {
        IsVisible = false;
    }

    // 给子类使用的通用属性赋值方法。
    // 只有新旧值不同才通知 View，避免每帧重复刷新 UI。
    protected bool SetProperty<T>(
        ref T field,
        T value,
        [CallerMemberName] string propertyName = null)
    {
        // EqualityComparer 可以同时处理值类型和引用类型的比较。
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        // 先写入新值，再通知订阅者，保证 View 读取到的是最新数据。
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    // 当一个集合或多个字段一起变化时使用，手动通知指定属性。
    protected void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    // View 或 Bridge 不再使用 ViewModel 时清理事件引用，避免对象被事件订阅持有。
    public virtual void Dispose()
    {
        PropertyChanged = null;
    }
}
