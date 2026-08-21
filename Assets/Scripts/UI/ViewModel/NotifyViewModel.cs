using System;

// 通用通知 HUD 的显示数据。
// ViewModel 不查询 ECS，只保存通知文本和当前是否显示。
public sealed class NotifyViewModel : UiViewModelBase
{
    public string Message { get; private set; } = string.Empty;

    // 显示一条新的通知，并替换之前的通知内容。
    public void Show(string message)
    {
        message ??= string.Empty;

        var messageChanged = !string.Equals(Message, message, StringComparison.Ordinal);
        Message = message;

        if (!IsVisible)
        {
            Show();
            return;
        }

        if (messageChanged)
        {
            NotifyPropertyChanged(nameof(Message));
        }
    }

    // 隐藏当前通知，但不销毁 View，方便下一波继续复用。
    public void HideNotification()
    {
        Hide();
    }
}
