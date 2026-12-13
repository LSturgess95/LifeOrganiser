namespace LifeOrganiser.ViewModels;

/// <summary>A screen in the main window. Refresh is called whenever it is shown or data changes.</summary>
public interface IPage
{
    void Refresh();
}
