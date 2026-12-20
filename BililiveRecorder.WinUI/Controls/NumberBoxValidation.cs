using BililiveRecorder.Core.Config;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BililiveRecorder.WinUI.Controls;

internal static class NumberBoxValidation
{
    public static bool ValidatePositiveInteger(this NumberBox field)
    {
        if (RecordingLimits.IsPositiveInteger(field.Value, field.Maximum))
            return true;

        field.Description = $"请输入 1 到 {field.Maximum:0} 之间的整数。";
        field.ValueChanged -= ClearError;
        field.ValueChanged += ClearError;
        field.Focus(FocusState.Programmatic);
        field.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (field.IsLoaded && field.Description is not null)
                field.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
        });
        return false;
    }

    private static void ClearError(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (RecordingLimits.IsPositiveInteger(args.NewValue, sender.Maximum))
        {
            sender.Description = null;
            sender.ValueChanged -= ClearError;
        }
    }
}
