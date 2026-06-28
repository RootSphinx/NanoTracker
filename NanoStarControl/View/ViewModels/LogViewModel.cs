using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NanoStarControl.Models;
using NanoStarControl.Services;

namespace NanoStarControl.ViewModels;

public partial class LogViewModel : ObservableObject
{
    private readonly DatabaseService _databaseService;

    public ObservableCollection<AppLog> Logs { get; } = new();

    public LogViewModel(DatabaseService databaseService)
    {
        _databaseService = databaseService;
    }

    [RelayCommand]
    private async Task LoadLogsAsync()
    {
        var dbLogs = await _databaseService.GetLogsDescAsync();
        
        Logs.Clear();
        foreach (var log in dbLogs)
        {
            Logs.Add(log);
        }
    }
}