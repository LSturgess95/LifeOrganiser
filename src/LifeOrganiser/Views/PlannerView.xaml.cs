using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LifeOrganiser.ViewModels;

namespace LifeOrganiser.Views;

/// <summary>
/// Drag and drop for the planner. The view model decides what's allowed (<see cref="PlannerViewModel.CanDrop"/>)
/// and saves the move (<see cref="PlannerViewModel.Drop"/>); this only wires up the mouse.
/// </summary>
public partial class PlannerView : UserControl
{
    private Point _pressedAt;

    public PlannerView() => InitializeComponent();

    private PlannerViewModel? Vm => DataContext as PlannerViewModel;

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressedAt = e.GetPosition(this);
        if (e.ClickCount == 2 && sender is FrameworkElement { DataContext: PlannerCardViewModel card })
        {
            Vm?.EditCommand.Execute(card);
            e.Handled = true;
        }
    }

    private void Card_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (sender is not FrameworkElement { DataContext: PlannerCardViewModel card } element || !card.CanMove) return;
        var moved = e.GetPosition(this) - _pressedAt;
        if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        if (Vm is { } vm) vm.IsNotPlannedDropTarget = false;
        DragDrop.DoDragDrop(element, new DataObject(typeof(PlannerCardViewModel), card), DragDropEffects.Move);
        ClearTargets();
    }

    private static PlannerCardViewModel? CardFrom(DragEventArgs e) =>
        e.Data.GetData(typeof(PlannerCardViewModel)) as PlannerCardViewModel;

    private void Day_DragOver(object sender, DragEventArgs e)
    {
        var ok = sender is FrameworkElement { DataContext: PlannerDayViewModel day } && CardFrom(e) is { } card
                 && Vm?.CanDrop(card, day.Date) == true;
        e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None;
        if (sender is FrameworkElement { DataContext: PlannerDayViewModel d }) d.IsDropTarget = ok;
        e.Handled = true;
    }

    private void Day_DragLeave(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PlannerDayViewModel day }) day.IsDropTarget = false;
    }

    private void Day_Drop(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PlannerDayViewModel day } && CardFrom(e) is { } card)
            Vm?.Drop(card, day.Date);
        ClearTargets();
        e.Handled = true;
    }

    private void NotPlanned_DragOver(object sender, DragEventArgs e)
    {
        var ok = CardFrom(e) is { } card && Vm?.CanDrop(card, null) == true;
        e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None;
        if (Vm is { } vm) vm.IsNotPlannedDropTarget = ok;
        e.Handled = true;
    }

    private void NotPlanned_DragLeave(object sender, DragEventArgs e)
    {
        if (Vm is { } vm) vm.IsNotPlannedDropTarget = false;
    }

    private void NotPlanned_Drop(object sender, DragEventArgs e)
    {
        if (CardFrom(e) is { } card) Vm?.Drop(card, null);
        ClearTargets();
        e.Handled = true;
    }

    private void ClearTargets()
    {
        if (Vm is not { } vm) return;
        vm.IsNotPlannedDropTarget = false;
        foreach (var d in vm.Days) d.IsDropTarget = false;
    }
}
