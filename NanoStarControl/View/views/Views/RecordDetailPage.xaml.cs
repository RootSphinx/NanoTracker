using NanoStarControl.ViewModels;

namespace NanoStarControl.Views;

[QueryProperty(nameof(RequestId), "requestId")]
public partial class RecordDetailPage : ContentPage
{
    private readonly RecordDetailViewModel _viewModel;

    public RecordDetailPage(RecordDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = _viewModel;
    }

    private string _requestId = string.Empty;
    public string RequestId
    {
        get => _requestId;
        set
        {
            _requestId = value;
            if (!string.IsNullOrEmpty(value) && _viewModel.LoadCommand.CanExecute(value))
                _viewModel.LoadCommand.Execute(value);
        }
    }
}
