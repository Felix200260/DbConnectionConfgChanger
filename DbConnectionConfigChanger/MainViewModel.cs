using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using DbConnectionConfigChanger.Models;
using DbConnectionConfigChanger.Services;
using System.Windows;

namespace DbConnectionConfigChanger
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private const string SupportDataSourceVariable = "LIS_SUPPORT_DATA_SOURCE";
        private const string RemoteDbHostVariable = "LIS_REMOTE_DB_HOST";
        private readonly ApiService _apiService;
        private readonly ConfigFileManager _configManager;
        private readonly LisLauncher _lisLauncher;
        private readonly LisFinder _lisFinder;

        private string _gpUpNumber;
        private string _statusMessage;
        private bool _isBusy;
        private LisInstallationInfo _lisInfo;
        private ObservableCollection<ClientData> _clients;
        private ObservableCollection<ClientData> _filteredClients;
        private ClientData _selectedClient;
        private string _searchPattern;
        private string _currentConfigUpText;
        private ClientData _currentConfigClient;
        private string _currentConfigDataSource;

        public MainViewModel()
        {
            try
            {
                _apiService = new ApiService();
                _configManager = new ConfigFileManager();
                _lisLauncher = new LisLauncher();
                _lisFinder = new LisFinder();

                Clients = new ObservableCollection<ClientData>();
                FilteredClients = new ObservableCollection<ClientData>();
                
                ApplyCommand = new RelayCommand(async () => await ApplyChangesAsync(), () => !IsBusy && !string.IsNullOrWhiteSpace(GpUpNumber));
                FindLisCommand = new RelayCommand(async () => await FindLisAsync(), () => !IsBusy);
                LoadClientsCommand = new RelayCommand(async () => await LoadClientsAsync(), () => !IsBusy);
                ConnectCommand = new RelayCommand<ClientData>(async (client) => await ConnectToClientAsync(client), (client) => !IsBusy && client != null);
                ConnectCurrentConfigCommand = new RelayCommand(async () => await ConnectCurrentConfigAsync(),
                    () => !IsBusy && !string.IsNullOrWhiteSpace(CurrentConfigDataSource));
                ConnectSupportCommand = new RelayCommand(async () => await ConnectSupportAsync(), () => !IsBusy);

                StatusMessage = "Инициализация...";
                Task.Run(async () => 
                {
                    await FindLisAsync();
                    await LoadClientsAsync();
                });
            }
            catch (Exception ex)
            {
                StatusMessage = $"Ошибка инициализации: {ex.Message}";
            }
        }

        public string GpUpNumber
        {
            get => _gpUpNumber;
            set
            {
                if (_gpUpNumber == value) return;
                _gpUpNumber = value;
                OnPropertyChanged(nameof(GpUpNumber));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public string StatusMessage
        {
            get => _statusMessage;
            set
            {
                if (_statusMessage == value) return;
                _statusMessage = value;
                OnPropertyChanged(nameof(StatusMessage));
            }
        }

        public string CurrentConfigUpText
        {
            get => _currentConfigUpText;
            set
            {
                if (_currentConfigUpText == value) return;
                _currentConfigUpText = value;
                OnPropertyChanged(nameof(CurrentConfigUpText));
            }
        }

        public ClientData CurrentConfigClient
        {
            get => _currentConfigClient;
            set
            {
                if (_currentConfigClient == value) return;
                _currentConfigClient = value;
                OnPropertyChanged(nameof(CurrentConfigClient));
            }
        }

        public string CurrentConfigDataSource
        {
            get => _currentConfigDataSource;
            set
            {
                if (_currentConfigDataSource == value) return;
                _currentConfigDataSource = value;
                OnPropertyChanged(nameof(CurrentConfigDataSource));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (_isBusy == value) return;
                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public string LisPath => _lisInfo?.LisExePath ?? "Не найден";

        public ObservableCollection<ClientData> Clients
        {
            get => _clients;
            set
            {
                if (_clients == value) return;
                _clients = value;
                OnPropertyChanged(nameof(Clients));
                FilterClients();
            }
        }

        public ObservableCollection<ClientData> FilteredClients
        {
            get => _filteredClients;
            set
            {
                if (_filteredClients == value) return;
                _filteredClients = value;
                OnPropertyChanged(nameof(FilteredClients));
            }
        }

        public ClientData SelectedClient
        {
            get => _selectedClient;
            set
            {
                if (_selectedClient == value) return;
                _selectedClient = value;
                OnPropertyChanged(nameof(SelectedClient));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public string SearchPattern
        {
            get => _searchPattern;
            set
            {
                if (_searchPattern == value) return;
                _searchPattern = value;
                OnPropertyChanged(nameof(SearchPattern));
                FilterClients();
            }
        }

        public ICommand ApplyCommand { get; }
        public ICommand FindLisCommand { get; }
        public ICommand LoadClientsCommand { get; }
        public ICommand ConnectCommand { get; }
        public ICommand ConnectCurrentConfigCommand { get; }
        public ICommand ConnectSupportCommand { get; }

        private async Task FindLisAsync()
        {
            IsBusy = true;
            StatusMessage = "Поиск ЛИС...";

            await Task.Run(() =>
            {
                try
                {
                    _lisInfo = _lisFinder.FindLis();
                }
                catch (Exception ex)
                {
                    System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                    {
                        StatusMessage = $"Ошибка поиска ЛИС: {ex.Message}";
                    });
                }
            });

            if (_lisInfo != null)
            {
                StatusMessage = $"ЛИС найден: {_lisInfo.LisExePath}";
            }
            else
            {
                StatusMessage = "ЛИС не найден. Укажите путь вручную или установите ЛИС.";
            }

            IsBusy = false;
            OnPropertyChanged(nameof(LisPath));
            RefreshCurrentConfigUpText();
        }

        private async Task LoadClientsAsync()
        {
            IsBusy = true;
            StatusMessage = "Загрузка списка УП...";

            await Task.Run(() =>
            {
                try
                {
                    var clients = _apiService.GetAllClients();
                    
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        Clients.Clear();
                        foreach (var client in clients.OrderBy(c => c.Id))
                        {
                            Clients.Add(client);
                        }
                        FilterClients();
                        RefreshCurrentConfigUpText();
                    });

                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        StatusMessage = $"Загружено {clients.Length} УП";
                    });
                }
                catch (Exception ex)
                {
                    Application.Current?.Dispatcher.Invoke(() =>
                    {
                        StatusMessage = $"Ошибка загрузки УП: {ex.Message}";
                    });
                }
            });

            IsBusy = false;
        }

        private void FilterClients()
        {
            if (string.IsNullOrWhiteSpace(SearchPattern))
            {
                var all = _clients.Where(c => !IsSupportClient(c)).ToList();
                FilteredClients = new ObservableCollection<ClientData>(all);
                return;
            }

            var searchTerm = SearchPattern.ToLower().Trim();
            var filtered = _clients.Where(c =>
                !IsSupportClient(c) &&
                (c.Id.ToString().Contains(searchTerm) ||
                 (c.ClinicName?.ToLower() ?? "").Contains(searchTerm) ||
                 (c.Abbreviation?.ToLower() ?? "").Contains(searchTerm) ||
                 (c.DbSid?.ToLower() ?? "").Contains(searchTerm))
            ).ToList();

            FilteredClients = new ObservableCollection<ClientData>(filtered);
        }

        private async Task ConnectToClientAsync(ClientData client)
        {
            if (_lisInfo == null)
            {
                StatusMessage = "Сначала найдите ЛИС на компьютере";
                return;
            }

            if (client == null)
            {
                StatusMessage = "Выберите УП из списка";
                return;
            }

            IsBusy = true;
            StatusMessage = $"Подключение к УП {client.Id}...";

            try
            {
                string dataSource = null;
                
                await Task.Run(() =>
                {
                    StatusMessage = "Обновление конфигурации...";
                    dataSource = GetClientDataSource(client);
                    _configManager.UpdateConnectionString(_lisInfo.ConfigFilePath, dataSource);
                });

                RefreshCurrentConfigUpText();
                StatusMessage = $"Конфигурация обновлена на: {dataSource}\n\nЗапуск ЛИС...\nОжидание окна входа...";

                await Task.Run(() =>
                {
                    _lisLauncher.LaunchLis(_lisInfo.LisExePath);
                });

                StatusMessage = $"Готово! ЛИС запущен, окно входа готово для УП {client.Id} ({client.ClinicName})";
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? "";
                StatusMessage = $"Ошибка: {ex.Message}\n{innerMessage}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ApplyChangesAsync()
        {
            if (_lisInfo == null)
            {
                StatusMessage = "Сначала найдите ЛИС на компьютере";
                return;
            }

            if (!long.TryParse(GpUpNumber, out var clientId))
            {
                StatusMessage = "Некорректный номер ГП/УП";
                return;
            }

            IsBusy = true;
            StatusMessage = "Обработка...";

            try
            {
                string dataSource = null;
                
                await Task.Run(() =>
                {
                    StatusMessage = "Получение данных с сервера...";
                    var client = _apiService.GetClientById(clientId);

                    StatusMessage = "Обновление конфигурации...";
                    dataSource = GetClientDataSource(client);
                    _configManager.UpdateConnectionString(_lisInfo.ConfigFilePath, dataSource);
                });

                RefreshCurrentConfigUpText();
                StatusMessage = $"Конфигурация обновлена на: {dataSource}\n\nЗапуск ЛИС...\nОжидание окна входа...";

                await Task.Run(() =>
                {
                    _lisLauncher.LaunchLis(_lisInfo.LisExePath);
                });

                StatusMessage = "Готово! ЛИС запущен, окно входа готово.";
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? "";
                StatusMessage = $"Ошибка: {ex.Message}\n{innerMessage}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ConnectCurrentConfigAsync()
        {
            if (_lisInfo == null)
            {
                StatusMessage = "Сначала найдите ЛИС на компьютере";
                return;
            }

            if (string.IsNullOrWhiteSpace(CurrentConfigDataSource))
            {
                StatusMessage = "Текущая УП в конфиге не найдена";
                return;
            }

            IsBusy = true;
            StatusMessage = $"Запуск ЛИС для текущей конфигурации: {CurrentConfigDataSource}...\nОжидание окна входа...";

            try
            {
                await Task.Run(() =>
                {
                    _lisLauncher.LaunchLis(_lisInfo.LisExePath);
                });

                StatusMessage = $"Готово! ЛИС запущен, окно входа готово для: {CurrentConfigDataSource}";
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? "";
                StatusMessage = $"Ошибка: {ex.Message}\n{innerMessage}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ConnectSupportAsync()
        {
            if (_lisInfo == null)
            {
                StatusMessage = "Сначала найдите ЛИС на компьютере";
                return;
            }

            IsBusy = true;
            StatusMessage = "Подключение к support...";

            try
            {
                var dataSource = Environment.GetEnvironmentVariable(SupportDataSourceVariable)?.Trim();
                if (string.IsNullOrWhiteSpace(dataSource))
                {
                    throw new InvalidOperationException($"Укажите источник данных support в {SupportDataSourceVariable}.");
                }

                await Task.Run(() =>
                {
                    StatusMessage = "Обновление конфигурации...";
                    _configManager.UpdateConnectionString(_lisInfo.ConfigFilePath, dataSource);
                });

                RefreshCurrentConfigUpText();
                StatusMessage = $"Конфигурация обновлена на: {dataSource}\n\nЗапуск ЛИС...\nОжидание окна входа...";

                await Task.Run(() =>
                {
                    _lisLauncher.LaunchLis(_lisInfo.LisExePath);
                });

                StatusMessage = "Готово! ЛИС запущен, окно входа готово для support.";
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException?.Message ?? "";
                StatusMessage = $"Ошибка: {ex.Message}\n{innerMessage}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private void RefreshCurrentConfigUpText()
        {
            if (_lisInfo == null)
            {
                CurrentConfigClient = null;
                CurrentConfigDataSource = null;
                CurrentConfigUpText = "Текущая УП в конфиге: неизвестно (ЛИС не найден)";
                return;
            }

            try
            {
                var dataSource = _configManager.GetCurrentDataSource(_lisInfo.ConfigFilePath);

                if (string.IsNullOrWhiteSpace(dataSource))
                {
                    CurrentConfigClient = null;
                    CurrentConfigDataSource = null;
                    CurrentConfigUpText = "Текущая УП в конфиге: не найдена";
                    return;
                }

                CurrentConfigDataSource = dataSource;
                var client = FindClientByDataSource(dataSource);
                if (client != null)
                {
                    CurrentConfigClient = client;
                    CurrentConfigUpText = $"Текущая УП в конфиге: {client.Id} ({client.ClinicName})";
                }
                else
                {
                    CurrentConfigClient = null;
                    CurrentConfigUpText = $"Текущая УП в конфиге: {dataSource}";
                }
            }
            catch (Exception ex)
            {
                CurrentConfigClient = null;
                CurrentConfigDataSource = null;
                CurrentConfigUpText = $"Текущая УП в конфиге: ошибка чтения ({ex.Message})";
            }
        }

        private ClientData FindClientByDataSource(string dataSource)
        {
            if (Clients == null || Clients.Count == 0) return null;

            if (!TryParseDataSource(dataSource, out var port, out var sid))
            {
                return null;
            }

            return Clients.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(c.DbSid) &&
                string.Equals(c.DbSid, sid, StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrWhiteSpace(port) ||
                 string.Equals(c.RemoteDbConnectionPort, port, StringComparison.OrdinalIgnoreCase)));
        }

        private bool TryParseDataSource(string dataSource, out string port, out string sid)
        {
            port = null;
            sid = null;

            if (string.IsNullOrWhiteSpace(dataSource)) return false;

            var trimmed = dataSource.Trim();
            var slashIndex = trimmed.LastIndexOf('/');
            if (slashIndex <= 0 || slashIndex >= trimmed.Length - 1) return false;

            sid = trimmed.Substring(slashIndex + 1);
            var hostPort = trimmed.Substring(0, slashIndex);

            var colonIndex = hostPort.LastIndexOf(':');
            if (colonIndex > 0 && colonIndex < hostPort.Length - 1)
            {
                port = hostPort.Substring(colonIndex + 1);
            }

            return true;
        }

        private static string GetClientDataSource(ClientData client)
        {
            var host = Environment.GetEnvironmentVariable(RemoteDbHostVariable)?.Trim();
            if (string.IsNullOrWhiteSpace(host))
            {
                throw new InvalidOperationException($"Укажите имя шлюза базы данных в {RemoteDbHostVariable}.");
            }

            return $"{host}:{client.RemoteDbConnectionPort}/{client.DbSid}";
        }

        private static bool IsSupportClient(ClientData client)
        {
            if (client == null) return false;
            var sid = client.DbSid?.Trim();
            return !string.IsNullOrEmpty(sid) &&
                   string.Equals(sid, "support", StringComparison.OrdinalIgnoreCase);
        }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;

        public RelayCommand(Action execute, Func<bool> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute?.Invoke() ?? true;
        }

        public void Execute(object parameter)
        {
            _execute();
        }
    }

    public class RelayCommand<T> : ICommand
    {
        private readonly Action<T> _execute;
        private readonly Func<T, bool> _canExecute;

        public RelayCommand(Action<T> execute, Func<T, bool> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute?.Invoke((T)parameter) ?? true;
        }

        public void Execute(object parameter)
        {
            _execute((T)parameter);
        }
    }
}
