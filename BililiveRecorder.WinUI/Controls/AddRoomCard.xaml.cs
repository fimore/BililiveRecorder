using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace BililiveRecorder.WinUI.Controls;

public sealed partial class AddRoomCard : UserControl
{
    public AddRoomCard()
    {
        InitializeComponent();
    }

    public event EventHandler<string>? AddRoomRequested;

    public void Clear() => RoomInputTextBox.Text = string.Empty;

    public void FocusInput() => RoomInputTextBox.Focus(FocusState.Programmatic);

    private void RequestAdd()
    {
        if (!string.IsNullOrWhiteSpace(RoomInputTextBox.Text))
            AddRoomRequested?.Invoke(this, RoomInputTextBox.Text);
    }

    private void AddButton_Click(object sender, RoutedEventArgs e) => RequestAdd();

    private void RoomInputTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            RequestAdd();
        }
    }
}
