using NinjaMvvm.Wpf;
using ScriptScripter.Processor.Data.Contracts;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ScriptScripter.DesktopApp.ViewModels
{
    public class MainViewModel : ScriptScripterViewModelBase
    {
        private readonly NinjaMvvm.Wpf.Abstractions.INavigator _navigator;
        private readonly Processor.Services.Contracts.IScriptContainerWatcherService _scriptContainerWatcherService;
        private readonly IScriptContainerRepository _scriptsContainerRepository;
        private readonly Processor.Data.Contracts.IConfigurationRepository _configurationRepository;
        private readonly Contracts.IViewModelFaultlessService _viewModelFaultlessService;
        private readonly Processor.Services.Contracts.IConfigurationFileUpgradeService _configurationFileUpgradeService;
        private readonly Contracts.IThemeService _themeService;
        private readonly Processor.Services.Contracts.IEventNotificationService _eventNotificationService;
        private readonly Processor.Services.Contracts.IContainerResolverService _containerResolverService;

        //public MainViewModel() { }//designer only   //removed because for somereason IoC is using this ctor instead of the correct one

        public MainViewModel(
            NinjaMvvm.Wpf.Abstractions.INavigator navigator,
            Processor.Services.Contracts.IScriptContainerWatcherService scriptContainerWatcherService,
            Processor.Data.Contracts.IScriptContainerRepository scriptsContainerRepository,
            Processor.Data.Contracts.IConfigurationRepository configurationRepository,
            Contracts.IViewModelFaultlessService viewModelFaultlessService,
            Processor.Services.Contracts.IEventNotificationService eventNotificationService,
            Processor.Services.Contracts.IConfigurationFileUpgradeService configurationFileUpgradeService,
            Contracts.IThemeService themeService,
            Processor.Services.Contracts.IContainerResolverService containerResolverService,
            NLog.ILogger logger)
            : base(logger)
        {
            ViewTitle = "ScriptScripter";
            this._navigator = navigator;
            this._scriptContainerWatcherService = scriptContainerWatcherService;
            _scriptsContainerRepository = scriptsContainerRepository;
            this._configurationRepository = configurationRepository;
            this._viewModelFaultlessService = viewModelFaultlessService;
            this._eventNotificationService = eventNotificationService;
            this._configurationFileUpgradeService = configurationFileUpgradeService;
            this._themeService = themeService;
            _containerResolverService = containerResolverService;
            if (_eventNotificationService != null)
                _eventNotificationService.ServerConnectionChanged += _eventNotificationService_ServerConnectionChanged;
        }


        private void _eventNotificationService_ServerConnectionChanged(object sender, EventArgs e)
        {
            var connectionParams = _configurationRepository.GetServerConnectionParameters();
            BindConnectionInfo(connectionParams);
        }

        protected override async Task<bool> OnReloadDataAsync(CancellationToken cancellationToken)
        {
            //first things first, upgrad config
            var upgradeResult = await _viewModelFaultlessService
                           .TryExecuteSyncAsAsync(() => _configurationFileUpgradeService.UpgradeFile());

            if (!upgradeResult.WasSuccessful)
                return false;

            var configurationInfo = new ViewModels.MainViewModel.ConfigurationInfo();

            var result = await _viewModelFaultlessService
                .TryExecuteSyncAsAsync(() =>
                {
                    configurationInfo.DeveloperName = _configurationRepository.GetDeveloperName();
                    configurationInfo.ServerConnectionParams = _configurationRepository.GetServerConnectionParameters();
                    configurationInfo.ThemeName = _configurationRepository.GetThemeName();
                    _scriptContainerWatcherService.BeginWatchingAllContainers();
                });

            if (!result.WasSuccessful)
                return false;


            if (!string.IsNullOrEmpty(configurationInfo.ThemeName))
                _themeService.ApplyTheme(name: configurationInfo.ThemeName);

            BindDeveloperName(configurationInfo.DeveloperName);
            BindConnectionInfo(configurationInfo.ServerConnectionParams);
            ReturnHome();

            return true;
        }

        private void BindConnectionInfo(Processor.Data.Models.ServerConnectionParameters connectionInfo)
        {
            if (string.IsNullOrEmpty(connectionInfo.Server))
            {
                ServerName = "- connection not set -";
                Authentication = null;
                return;
            }
            ServerName = connectionInfo.Server;

            if (connectionInfo.UseTrustedConnection)
                Authentication = "Integrated Security";
            else
                Authentication = $"{connectionInfo.Username} ********";
        }

        private void BindDeveloperName(string developerName)
        {
            if (string.IsNullOrEmpty(developerName))
                this.DeveloperName = "- developer name not set -";
            else
                this.DeveloperName = developerName;
        }

        protected override void OnLoadDesignData()
        {
            DeveloperName = "Jack Sparrow";
            ServerName = "(local)\\instance";
            Authentication = "Integrated Security";
        }

        public string DeveloperName
        {
            get { return GetField<string>(); }
            set { SetField(value); }
        }

        public string ServerName
        {
            get { return GetField<string>(); }
            set { SetField(value); }
        }

        public string Authentication
        {
            get { return GetField<string>(); }
            set { SetField(value); }
        }

        public bool IsOnHomeView
        {
            get { return GetField<bool>(); }
            set { SetField(value); }
        }

        //NOTE: this Prop is One way to Source, we don't change the Model from here, we only have this here so we can know if we are "home" or not
        public ScriptScripterViewModelBase ContentViewModel
        {
            get { return GetField<ScriptScripterViewModelBase>(); }
            set
            {
                if (SetField(value))
                {
                    if (value != null && value is DatabaseListViewModel)
                        IsOnHomeView = true;
                    else
                        IsOnHomeView = false;
                }
            }
        }

        #region ReturnHome Command

        private RelayCommand _returnHomeCommand;
        public RelayCommand ReturnHomeCommand
        {
            get
            {
                if (_returnHomeCommand == null)
                    _returnHomeCommand = new RelayCommand((param) => this.ReturnHome(), (param) => this.CanReturnHome());
                return _returnHomeCommand;
            }
        }

        public bool CanReturnHome()
        {
            return true;
        }

        /// <summary>
        /// Executes the ReturnHome command 
        /// </summary>
        public void ReturnHome()
        {
            _navigator.NavigateTo<DatabaseListViewModel>();
        }

        #endregion

        #region ChangeServer Command

        private RelayCommand _changeServerCommand;
        public RelayCommand ChangeServerCommand
        {
            get
            {
                if (_changeServerCommand == null)
                    _changeServerCommand = new RelayCommand((param) => this.ChangeServer(), (param) => this.CanChangeServer());
                return _changeServerCommand;
            }
        }

        public bool CanChangeServer()
        {
            return true;
        }

        /// <summary>
        /// Executes the ChangeServer command 
        /// </summary>
        public void ChangeServer()
        {
            _navigator.ShowDialog<DatabaseConnectionViewModel>();
        }

        #endregion

        #region ChangeDeveloper Command

        private RelayCommand _changeDeveloperCommand;
        public RelayCommand ChangeDeveloperCommand
        {
            get
            {
                if (_changeDeveloperCommand == null)
                    _changeDeveloperCommand = new RelayCommand((param) => this.ChangeDeveloper(), (param) => this.CanChangeDeveloper());
                return _changeDeveloperCommand;
            }
        }

        public bool CanChangeDeveloper()
        {
            return true;
        }

        /// <summary>
        /// Executes the ChangeDeveloper command 
        /// </summary>
        public void ChangeDeveloper()
        {

            _navigator.ShowDialog<DeveloperNameViewModel>();

            BindDeveloperName(_configurationRepository.GetDeveloperName());
        }

        #endregion

        #region ChangeTheme Command

        private RelayCommand _changeThemeCommand;
        public RelayCommand ChangeThemeCommand
        {
            get
            {
                if (_changeThemeCommand == null)
                    _changeThemeCommand = new RelayCommand((param) => this.ChangeTheme(), (param) => this.CanChangeTheme());
                return _changeThemeCommand;
            }
        }

        public bool CanChangeTheme()
        {
            return true;
        }

        /// <summary>
        /// Executes the ChangeTheme command 
        /// </summary>
        public void ChangeTheme()
        {
            _navigator.ShowDialog<SelectThemeViewModel>();
        }

        #endregion

        #region ChangeScriptFolder Command

        private RelayCommand _changeScriptFolderCommand;

        public RelayCommand ChangeScriptFolderCommand
        {
            get
            {
                if (_changeScriptFolderCommand == null)
                    _changeScriptFolderCommand = new RelayCommand((param) => this.ChangeScriptFolder(), (param) => this.CanChangeScriptFolder());
                return _changeScriptFolderCommand;
            }
        }

        public bool CanChangeScriptFolder()
        {
            return true;
        }

        /// <summary>
        /// Executes the ChangeScriptFolder command 
        /// </summary>
        public void ChangeScriptFolder()
        {
            //throw new NotImplementedException();
        }

        #endregion


        //HACK: this is a hack to get the Add New Script dialog to show when the app is started with the -a param
        internal void AddNewScriptForContainer(string addScriptContainerPath, bool useClipboardForNewScript, string newScriptComment = null)
        {
            //this is called during app startup, before the main window has rendered/activated. Any dialog shown synchronously
            //here (container picker, not-found message) ends up behind the main window once it activates, so defer ALL of it
            Task.Run(async () =>
            {
                //the delay is really not necessary, but it looks a little better if we wait a second before showing the dialog
                await Task.Delay(1000);
                //use dispatcher because we just Ran a task which could mean we are on a different thread
                App.Current.Dispatcher.Invoke(() => _viewModelFaultlessService.TryExecute(() => this.ShowAddNewScriptForContainer(addScriptContainerPath, useClipboardForNewScript, newScriptComment)));
            });
        }

        private void ShowAddNewScriptForContainer(string addScriptContainerPath, bool useClipboardForNewScript, string newScriptComment)
        {
            var resolution = _containerResolverService.ResolveForPath(addScriptContainerPath);

            Processor.Data.Models.ScriptContainer scriptContainer;
            string worktreeName = null;

            if (resolution.Matches.Count == 1)
            {
                scriptContainer = resolution.Matches[0];
            }
            else if (resolution.Matches.Count > 1)
            {
                scriptContainer = this.PickScriptContainer(resolution.Matches);
                if (scriptContainer == null)
                    return; //user cancelled the picker
            }
            else
            {
                this.ShowContainerNotFoundDialog(addScriptContainerPath, resolution);
                return;
            }

            if (resolution.IsWorktree)
            {
                worktreeName = resolution.WorktreeName;
                scriptContainer = _containerResolverService.BuildTransientWorktreeContainer(scriptContainer, addScriptContainerPath);
            }

            string sqlScript = null;
            if (useClipboardForNewScript)
            {
                sqlScript = _viewModelFaultlessService.TryExecute(() => System.Windows.Clipboard.GetText())?.ReturnValue;
            }

            _navigator.ShowDialog<ScriptViewModel>(vm => vm.Init(scriptContainer, sqlScript, worktreeName, newScriptComment));
        }

        //HACK: same hack as AddNewScriptForContainer, so -o also works when the app is started with it
        internal void OpenDatabaseScriptsForContainer(string openContainerPath)
        {
            //this is called during app startup, before the main window has rendered/activated and before
            //OnReloadDataAsync's own ReturnHome() navigation has necessarily run - defer so our navigation
            //to DatabaseScriptsViewModel happens after that one, and always wins
            Task.Run(async () =>
            {
                await Task.Delay(1000);
                App.Current.Dispatcher.Invoke(() => _viewModelFaultlessService.TryExecute(() => this.ShowDatabaseScriptsForContainer(openContainerPath)));
            });
        }

        private void ShowDatabaseScriptsForContainer(string openContainerPath)
        {
            var resolution = _containerResolverService.ResolveForPath(openContainerPath);

            Processor.Data.Models.ScriptContainer scriptContainer;
            string worktreeName = null;

            if (resolution.Matches.Count == 1)
            {
                scriptContainer = resolution.Matches[0];
            }
            else if (resolution.Matches.Count > 1)
            {
                scriptContainer = this.PickScriptContainer(resolution.Matches);
                if (scriptContainer == null)
                    return; //user cancelled the picker
            }
            else
            {
                this.ShowContainerNotFoundDialog(openContainerPath, resolution);
                return;
            }

            if (resolution.IsWorktree)
            {
                worktreeName = resolution.WorktreeName;
                scriptContainer = _containerResolverService.BuildTransientWorktreeContainer(scriptContainer, openContainerPath);
            }

            _navigator.NavigateTo<DatabaseScriptsViewModel>(vm => vm.Init(scriptContainer, worktreeName));
        }

        private Processor.Data.Models.ScriptContainer PickScriptContainer(System.Collections.Generic.List<Processor.Data.Models.ScriptContainer> options)
        {
            var pickerViewModel = _navigator.ShowDialog<SelectScriptContainerViewModel>(vm => vm.Init(options));
            return pickerViewModel.SelectedContainer;
        }

        private void ShowContainerNotFoundDialog(string searchedContainerPath, Processor.Dto.ContainerResolutionResult resolution)
        {
            var allContainers = _scriptsContainerRepository.GetAll().ToList();
            var allContainersMessage = string.Join("\r\n", allContainers.Select(x => x.ScriptContainerPath));

            var detailsMessage = !resolution.IsWorktree
                ? $"The path specified was: '{searchedContainerPath}' which does not match any of these:\r\n--------------------\r\n{allContainersMessage}"
                : $"The path specified was: '{searchedContainerPath}', detected as a git worktree.\r\n"
                    + $"Worktree root: '{resolution.WorktreeRoot}'\r\n"
                    + $"Resolved main checkout root: '{resolution.MainCheckoutRoot}'\r\n"
                    + $"Candidate path searched for: '{resolution.CandidatePath}', which does not match any of these:\r\n--------------------\r\n{allContainersMessage}";

            _navigator.ShowDialog<MessageBoxViewModel>(initAction: vm =>
            {
                vm.Init("Error", "The specified script container was not found", MessageBoxViewModel.MessageBoxButton.OK, MessageBoxViewModel.MessageBoxImage.Exclamation);
                vm.MoreDetailsMessage = detailsMessage;
                vm.CanShowMoreDetails = true;
                vm.MoreDetailsCaption = "More details";
            });
        }

        private class ConfigurationInfo
        {
            public string ThemeName { get; set; }
            public string DeveloperName { get; set; }
            public Processor.Data.Models.ServerConnectionParameters ServerConnectionParams { get; set; }

        }
    }
}
