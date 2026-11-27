using System.Windows;
using System.Windows.Controls;
using FIASCO.ViewModels;

namespace FIASCO.Views;

/// <summary>
/// Picks how a result group is drawn. A module can supply its own template by
/// adding a resource keyed "ResultGroupTemplate.&lt;module id&gt;" (see ResultTemplates.xaml);
/// every other module uses "ResultGroupTemplate.Default".
/// </summary>
public class ResultGroupTemplateSelector : DataTemplateSelector
{
    public const string KeyPrefix = "ResultGroupTemplate.";

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        if (item is not ResultGroupViewModel group || container is not FrameworkElement element)
            return base.SelectTemplate(item, container);

        return element.TryFindResource(KeyPrefix + group.ModuleId) as DataTemplate
               ?? element.TryFindResource(KeyPrefix + "Default") as DataTemplate;
    }
}
