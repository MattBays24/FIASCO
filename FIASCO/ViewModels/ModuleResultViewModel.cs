using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FIASCO.Core.Modules;
using FIASCO.Services;

namespace FIASCO.ViewModels;

/// <summary>
/// One module's section on the results page: its name, a summary line
/// and its groups. Every ticked module gets a section, even when it found nothing.
/// </summary>
public class ModuleResultViewModel : ObservableObject
{
    public ModuleResultViewModel(ModuleResult result, IEnumerable<ResultGroupViewModel> groups)
    {
        ModuleId = result.ModuleId;
        ModuleName = result.ModuleName;
        FailedFiles = result.FailedFiles;
        Note = result.Note;
        Groups = new ObservableCollection<ResultGroupViewModel>(groups);

        foreach (var group in Groups)
        {
            group.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(ResultGroupViewModel.RecoverableBytes))
                    RaiseSummaryChanged();
            };
        }

        Groups.CollectionChanged += (_, _) => RaiseSummaryChanged();
    }

    public string ModuleId { get; }

    public string ModuleName { get; }

    /// <summary>A Segoe MDL2 Assets glyph for the section heading.</summary>
    public string Icon => ModuleIcons.For(ModuleId);

    public int FailedFiles { get; }

    /// <summary>An extra line from the module, such as how many files its safety rules left out.</summary>
    public string? Note { get; }

    public bool HasNote => !string.IsNullOrEmpty(Note);

    public ObservableCollection<ResultGroupViewModel> Groups { get; }

    public bool HasResults => Groups.Count > 0;

    public string SummaryText
    {
        get
        {
            if (Groups.Count == 0)
                return "Nothing found.";

            long recoverable = Groups.Sum(group => group.RecoverableBytes);
            int files = Groups.Sum(group => group.FileCount);

            return $"{Groups.Count:N0} group(s), {files:N0} file(s)  •  " +
                   $"{FileSizeFormatter.Format(recoverable)} to recover";
        }
    }

    private void RaiseSummaryChanged()
    {
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(SummaryText));
    }
}
