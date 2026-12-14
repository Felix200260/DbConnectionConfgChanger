using System.Windows;
using System.Windows.Input;
using DbConnectionConfigChanger.Models;

namespace DbConnectionConfigChanger
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainViewModel();
        }

        private void ClientsListBox_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var viewModel = DataContext as MainViewModel;
            if (viewModel?.SelectedClient != null && viewModel.ConnectCommand.CanExecute(viewModel.SelectedClient))
            {
                viewModel.ConnectCommand.Execute(viewModel.SelectedClient);
            }
        }
    }
}
