//#define DEMO

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CarinaStudio.AppSuite;
using CarinaStudio.AppSuite.Controls;
using CarinaStudio.AppSuite.Input;
using CarinaStudio.AppSuite.Media;
using CarinaStudio.AppSuite.Product;
using CarinaStudio.Collections;
using CarinaStudio.Configuration;
using CarinaStudio.Input;
using CarinaStudio.Logging;
using CarinaStudio.Threading;
using CarinaStudio.VisualTree;
using CarinaStudio.ULogViewer.Controls;
using CarinaStudio.ULogViewer.Logs.Profiles;
using CarinaStudio.ULogViewer.ViewModels;
using CarinaStudio.Windows.Input;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Input;
using TabItem = CarinaStudio.AppSuite.Controls.TabItem;

namespace CarinaStudio.ULogViewer
{
	/// <summary>
	/// Main window.
	/// </summary>
	class MainWindow : MainWindow<IULogViewerApplication, Workspace>, INotificationPresenter
	{
		// Static fields.
		static readonly StyledProperty<bool> CanCloseSessionTabItemsRightOfCurrentProperty = AvaloniaProperty.Register<MainWindow, bool>(nameof(CanCloseSessionTabItemsRightOfCurrent));
		static readonly DataFormat<byte[]> DraggingSessionFormat = DataFormat.CreateBytesApplicationFormat("DraggingSession");
		static readonly StyledProperty<bool> HasMultipleSessionsProperty = AvaloniaProperty.Register<MainWindow, bool>(nameof(HasMultipleSessions));
		static readonly SettingKey<bool> IsBuiltInFontSuggestionShownKey = new("MainWindow.IsBuiltInFontSuggestionShown");
		static bool IsLogProfileMatchingPromotionDialogShown;
		static readonly SettingKey<bool> IsUsingAddTabButtonToSelectLogProfileTutorialShownKey = new("MainWindow.IsUsingAddTabButtonToSelectLogProfileTutorialShown");
		static bool IsReactivatingProVersionHintDialogShown;
		static bool IsRefreshingAppIconOnMacOSHintDialogShown;
		static readonly SettingKey<string> LogProfileMatchingPromotionShownForVersionKey = new("MainWindow.LogProfileMatchingPromotionShownForVersion", "");
		static MainWindow? MainWindowToActivateProVersion;
		static readonly string[] NativeMenuItemIconResourceNames =
		[
			"Icon.Layout.Horizontal",
			"Icon.Layout.Tile",
			"Icon.Layout.Vertical",
		];


		// Fields.
		IDisposable? activeFilteringProgressObserverToken;
		bool areNativeMenuItemHeadersRefreshNeeded;
		bool areULogViewerInitialDialogsShown;
		Session? attachedActiveSession;
		readonly ScheduledAction focusOnTabItemContentAction;
		readonly Dictionary<NativeMenuItem, IDisposable> nativeMenuItemHeaderBindingTokens = new();
		readonly NotificationPresenter notificationPresenter;
		readonly ScheduledAction selectAndSetLogProfileAction;
		readonly DataTemplate sessionTabItemHeaderTemplate;
		readonly Dictionary<SessionView, List<IDisposable>> sessionViewPropertyObserverTokens = new();
		readonly Stopwatch stopwatch = new();
		readonly ScheduledAction updateSysTaskBarAction;
		readonly AppSuite.Controls.TabControl tabControl;
		readonly ScheduledAction tabControlSelectionChangedAction;
		readonly ObservableList<TabItem> tabItems = new();


		/// <summary>
		/// Initialize new <see cref="MainWindow"/> instance.
		/// </summary>
		public MainWindow()
		{
			// create commands
			this.ClearCustomSessionTitleCommand = new Command<TabItem>(this.ClearCustomSessionTitle);
			this.CloseSessionTabItemCommand = new Command<TabItem>(this.CloseSessionTabItem);
			this.CloseSessionTabItemsOtherThanCommand = new Command<TabItem>(this.CloseSessionTabItemsOtherThan);
			this.CloseSessionTabItemsRightOfCommand = new Command<TabItem>(this.CloseSessionTabItemsRightOf);
			this.MoveSessionToNewWorkspaceCommand = new Command<TabItem>(this.MoveSessionToNewWorkspace);
			this.SetCustomSessionTitleCommand = new Command<TabItem>(this.SetCustomSessionTitle);
			
			// create icons for native menu items
			this.UpdateNativeMenuItemIcons();

			// initialize.
			AvaloniaXamlLoader.Load(this);
			if (Platform.IsMacOS)
				NativeMenu.SetMenu(this, (NativeMenu)this.Resources["nativeMenu"].AsNonNull());

			// find templates
			this.sessionTabItemHeaderTemplate = (DataTemplate)this.DataTemplates.First(it => it is DataTemplate dt && dt.DataType == typeof(Session));

			// setup controls
			this.notificationPresenter = this.Get<NotificationPresenter>(nameof(notificationPresenter));
			this.tabControl = this.Get<AppSuite.Controls.TabControl>(nameof(tabControl)).Also(it =>
			{
				it.GetObservable(SelectingItemsControl.SelectedIndexProperty).Subscribe(_ =>
				{
					// [Workaround] TabControl.SelectionChanged will be raised unexpectedly when selection change in log list box in SessionView
					this.tabControlSelectionChangedAction?.Schedule(); // Should not call OnTabControlSelectionChanged() directly because of timing issue that SelectedIndex will be changed temporarily when attaching to Workspace
				});
			});
			this.tabItems.AddRange(this.tabControl.Items.Cast<TabItem>());
			this.tabControl.Items.Clear();
			this.tabControl.ItemsSource = this.tabItems;

			// setup native menu items
			if (Platform.IsMacOS)
			{
				NativeMenu.GetMenu(this)?.Let(nativeMenu =>
				{
					for (var i = nativeMenu.Items.Count - 1; i >= 0; --i)
					{
						if (nativeMenu.Items[i] is not NativeMenuItem menuItem)
							continue;
						switch (menuItem.CommandParameter as string)
						{
							case "Tools":
								for (var j = (menuItem.Menu?.Items?.Count).GetValueOrDefault() - 1; j >= 0; --j)
								{
									if (menuItem.Menu!.Items![j] is not NativeMenuItem subMenuItem)
										continue;
									switch (subMenuItem.CommandParameter as string)
									{
										case "EditConfiguration":
										case "EditPersistentState":
										case "TakeMemorySnapshot":
											if (!this.Application.IsDebugMode)
											{
												this.DisposeNativeMenuItem(subMenuItem);
												menuItem.Menu.Items.RemoveAt(j);
											}
											break;
										case "SelfTesting":
											if (!this.Application.IsTestingMode)
											{
												this.DisposeNativeMenuItem(subMenuItem);
												menuItem.Menu.Items.RemoveAt(j);
											}
											break;
									}
								}
								break;
						}
					}
				});
			}
			this.UpdateToolMenuItems();

			// create scheduled actions
			this.focusOnTabItemContentAction = new(() =>
			{
				((this.tabControl.SelectedItem as TabItem)?.Content as Control)?.Focus();
			});
			this.selectAndSetLogProfileAction = new(this.SelectAndSetLogProfile);
			this.updateSysTaskBarAction = new(() =>
			{
				// check state
				if (this.IsClosed)
					return;

				// get session
				var session = (this.DataContext as Workspace)?.ActiveSession;
				if (session == null)
				{
					this.TaskbarIconProgressState = TaskbarIconProgressState.None;
					return;
				}

				// update task bar
				if (session.HasAllDataSourceErrors)
				{
					this.TaskbarIconProgressState = TaskbarIconProgressState.Error;
					this.TaskbarIconProgress = Platform.IsWindows ? 1.0 : 0.0;
				}
				else if (session.IsProcessingLogs)
				{
					if (session.IsReadingLogs)
					{
						this.TaskbarIconProgressState = session.IsReadingLogsContinuously 
							? TaskbarIconProgressState.None 
							: TaskbarIconProgressState.Indeterminate;
					}
					else if (double.IsFinite(session.LogFiltering.FilteringProgress))
					{
						this.TaskbarIconProgressState = TaskbarIconProgressState.Normal;
						this.TaskbarIconProgress = session.LogFiltering.FilteringProgress;
					}
					else
						this.TaskbarIconProgressState = TaskbarIconProgressState.None;
				}
				else if (session.IsLogsReadingPaused || session.IsWaitingForDataSources)
				{
					this.TaskbarIconProgressState = TaskbarIconProgressState.Paused;
					this.TaskbarIconProgress = Platform.IsWindows ? 1.0 : 0.0;
				}
				else
					this.TaskbarIconProgressState = TaskbarIconProgressState.None;
			});
			this.tabControlSelectionChangedAction = new(this.OnTabControlSelectionChanged);

			// attach to self
			this.GetObservable(IsActiveProperty).Subscribe(isActive =>
			{
				if (isActive && this.FocusManager.GetFocusedElement() is not TextBox)
					((this.tabControl.SelectedItem as TabItem)?.Content as Control)?.Focus();
			});
			this.AddHandler(KeyDownEvent, this.OnPreviewKeyDown, RoutingStrategies.Tunnel);
			this.AddHandler(KeyUpEvent, this.OnPreviewKeyUp, RoutingStrategies.Tunnel);
			
			// attach to application
			this.Application.StringsUpdated += this.OnApplicationStringsUpdated;

			// start stopwatch
			if (this.Application.IsDebugMode)
				this.stopwatch.Start();
		}


		/// <inheritdoc/>
		public void AddNotification(Notification notification)
		{
			if (notification.Icon is null)
				notification.BindToResource(Notification.IconProperty, this, "Image/Icon.Information.Colored.Gradient");
			this.notificationPresenter.AddNotification(notification);
		}


		// Attach to active session.
		void AttachToActiveSession(Session session)
		{
			if (this.attachedActiveSession == session)
				return;
			this.DetachFromActiveSession();
			session.PropertyChanged += this.OnActiveSessionPropertyChanged;
			this.activeFilteringProgressObserverToken = session.LogFiltering.GetValueAsObservable(LogFilteringViewModel.FilteringProgressProp).Subscribe(_ =>
				this.updateSysTaskBarAction.Schedule());
			this.attachedActiveSession = session;
			this.updateSysTaskBarAction.Schedule();
		}


		/// <summary>
		/// Check whether at least one tab item is at the right of current tab item or not.
		/// </summary>
		public bool CanCloseSessionTabItemsRightOfCurrent => this.GetValue(CanCloseSessionTabItemsRightOfCurrentProperty);


		/// <summary>
		/// Reset title of current session.
		/// </summary>
		public void ClearCurrentCustomSessionTitle() =>
			(this.tabControl.SelectedItem as TabItem)?.Let(this.ClearCustomSessionTitle);


		// Reset title of session.
#pragma warning disable CA1822
		void ClearCustomSessionTitle(TabItem tabItem)
		{
			if (tabItem.DataContext is Session session)
				session.CustomTitle = null;
		}
#pragma warning restore CA1822


		/// <summary>
		/// Command to reset title of session.
		/// </summary>
		public ICommand ClearCustomSessionTitleCommand { get; }


		/// <summary>
		/// Close all session tab items.
		/// </summary>
		public void CloseAllSessionTabItems()
		{
			foreach (var tabItem in this.tabItems.Where(it => it.DataContext is Session).ToArray())
				this.CloseSessionTabItem(tabItem);
		}


		// Close current session tab item.
		public void CloseCurrentSessionTabItem() =>
			(this.tabControl.SelectedItem as TabItem)?.Let(this.CloseSessionTabItem);


		// Close session tab.
		void CloseSessionTabItem(TabItem tabItem)
        {
			// find index and session
			if (this.DataContext is not Workspace workspace)
				return;
			if (tabItem.DataContext is not Session session)
				return;
			var index = this.tabItems.IndexOf(tabItem);
			if (index < 0)
				return;
			
			this.Logger.LogTrace("Close session at position {index}", index);

			// select neighbor tab item
			if (this.tabControl.SelectedIndex == index)
			{
				if (index < this.tabItems.Count - 2)
					this.tabControl.SelectedIndex = (index + 1);
				else if (index > 0)
					this.tabControl.SelectedIndex = (index - 1);
			}

			// close session or reset log profile
			if (!this.HasMultipleMainWindows 
			    && workspace.Sessions.Count == 1 
			    && workspace.Sessions[0] == session)
			{
				if (session.LogProfile is null)
					return;
				if (session.ResetLogProfileCommand.TryExecute())
				{
					this.selectAndSetLogProfileAction.Schedule();
					return;
				}
			}
			_ = workspace.DetachAndCloseSession(session);
        }


		/// <summary>
		/// Command to close session tab.
		/// </summary>
		public ICommand CloseSessionTabItemCommand { get; }


		// Close all session tab items except for given one.
		void CloseSessionTabItemsOtherThan(TabItem tabItem)
		{
			foreach (var otherTabItem in this.tabItems.Where(it => it != tabItem && it.DataContext is Session).ToArray())
				this.CloseSessionTabItem(otherTabItem);
		}


		/// <summary>
		/// Command to close all session tab items except for given one.
		/// </summary>
		public ICommand CloseSessionTabItemsOtherThanCommand { get; }


		/// <summary>
		/// Close all session tab items except for current one.
		/// </summary>
		public void CloseSessionTabItemsOtherThanCurrent() =>
			(this.tabControl.SelectedItem as TabItem)?.Let(this.CloseSessionTabItemsOtherThan);


		// Close all session tab items at the right of given one.
		void CloseSessionTabItemsRightOf(TabItem tabItem)
		{
			var index = this.tabItems.IndexOf(tabItem);
			if (index < 0)
				return;
			foreach (var rightTabItem in this.tabItems.Skip(index + 1).Where(it => it.DataContext is Session).ToArray())
				this.CloseSessionTabItem(rightTabItem);
		}


		/// <summary>
		/// Command to close all session tab items at the right of given one.
		/// </summary>
		public ICommand CloseSessionTabItemsRightOfCommand { get; }


		/// <summary>
		/// Close all session tab items at the right of current one.
		/// </summary>
		public void CloseSessionTabItemsRightOfCurrent() =>
			(this.tabControl.SelectedItem as TabItem)?.Let(this.CloseSessionTabItemsRightOf);


		/// <summary>
		/// Show new main window.
		/// </summary>
		public void CreateMainWindow() =>
			this.Application.ShowMainWindowAsync();


		/// <summary>
		/// Create new TabItem with new session.
		/// </summary>
		public void CreateTabItem()
		{
			if (this.DataContext is not Workspace workspace)
				return;
			workspace.ActiveSession = workspace.CreateAndAttachSession();
			this.selectAndSetLogProfileAction.Schedule();
		}


		// Create new TabItem for given session.
		TabItem CreateTabItemForSession(Session session)
		{
			// create header
			var header = this.sessionTabItemHeaderTemplate.Build(session).AsNonNull();
			if (Platform.IsMacOS)
			{
				(this.Application as App)?.Let(app =>
					header.FindDescendantOfTypeAndName<Panel>("Content")?.Let(app.EnsureClosingToolTipIfWindowIsInactive));
			}

			// setup context menu of header
			header.ContextMenu?.Let(contextMenu =>
			{
				contextMenu.Opening += (_, _) => this.UpdateCloseTabsRightMenuItem(contextMenu, session);
			});
			
			// create session view
			var sessionView = new SessionView
			{
				HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
				VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch,
			};

			// setup session view
			var propertyObserverTokens = new List<IDisposable>
			{
				sessionView.GetObservable(SessionView.AreAllTutorialsShownProperty).Subscribe(shown =>
				{
					if (shown)
						this.selectAndSetLogProfileAction.Schedule();
				}),
				sessionView.GetObservable(SessionView.CanEditCurrentScriptLogDataSourceProviderProperty).Subscribe(_ =>
				{
					if (sessionView == (this.tabControl.SelectedItem as TabItem)?.Content)
						this.UpdateToolMenuItems();
				}),
			};
			sessionView.DataContext = session;
			this.sessionViewPropertyObserverTokens[sessionView] = propertyObserverTokens;

			// create tab item
			return new TabItem
			{
				Content = sessionView,
				DataContext = session,
				Header = header,
			};
		}


		// Detach from active session
		void DetachFromActiveSession()
        {
			if (this.attachedActiveSession == null)
				return;
			this.attachedActiveSession.PropertyChanged -= this.OnActiveSessionPropertyChanged;
			this.activeFilteringProgressObserverToken = this.activeFilteringProgressObserverToken.DisposeAndReturnNull();
			this.attachedActiveSession = null;
			this.updateSysTaskBarAction.Reschedule();
        }
		
		
		// Dispose native menu item properly.
		void DisposeNativeMenuItem(NativeMenuItem menuItem)
		{
			menuItem.Menu?.Let(menu =>
			{
				foreach (var item in menu.Items)
				{
					if (item is NativeMenuItem menuItem)
						this.DisposeNativeMenuItem(menuItem);
				}
				menu.Items.Clear();
			});
		}


		// Dispose tab item for session.
		void DisposeSessionTabItem(TabItem tabItem)
		{
			if (tabItem.DataContext is not Session)
				return;
			var startTime = this.stopwatch.IsRunning ? this.stopwatch.ElapsedMilliseconds : 0;
			tabItem.DataContext = null;
			if (startTime > 0)
            {
				var time = this.stopwatch.ElapsedMilliseconds;
				this.Logger.LogTrace("[Performance] Took {duration} ms to detach session from tab item", time - startTime);
				startTime = time;
            }
			(tabItem.Content as Control)?.Let(it =>
			{
				if (it is SessionView sessionView)
				{
					if (this.sessionViewPropertyObserverTokens.Remove(sessionView, out var tokens))
					{
						foreach (var token in tokens)
							token.Dispose();
					}
					sessionView.DataContext = null;
				}
				it.DataContext = null;
				tabItem.Content = null;
			});
			(tabItem.Header as Control)?.Let(it =>
			{
				it.DataContext = null;
				tabItem.Header = null;
			});
			if (startTime > 0)
				this.Logger.LogTrace("[Performance] Took {duration} ms to detach session from session view and header", this.stopwatch.ElapsedMilliseconds - startTime);
		}


		/// <summary>
		/// Edit application configuration.
		/// </summary>
		public void EditConfiguration()
		{
			var keys = new List<SettingKey>(SettingKey.GetDefinedKeys<AppSuite.ConfigurationKeys>());
			keys.AddRange(SettingKey.GetDefinedKeys<ConfigurationKeys>());
			keys.AddRange(SettingKey.GetDefinedKeys<SimpleVirtualizingStackPanel>());
			_ = new SettingsEditorDialog()
			{
				SettingKeys = keys,
				Settings = this.Application.Configuration,
			}.ShowDialog(this);
		}


		/// <summary>
		/// Edit script log data source provider which is currently used.
		/// </summary>
		public void EditCurrentScriptLogDataSourceProvider()
		{ }


#if DEBUG
		/// <summary>
		/// Edit given log analysis script set file.
		/// </summary>
		public void EditLogAnalysisScriptSetFile()
		{ }
#endif


		/// <summary>
		/// Edit PATH environment variable.
		/// </summary>
		public void EditPathEnvironmentVariable() =>
			_ = new PathEnvVarEditorDialog().ShowDialog(this);


		/// <summary>
		/// Edit application persistent state.
		/// </summary>
		public void EditPersistentState()
		{
			var keys = new List<SettingKey>(this.Application.PersistentState.Keys);
#if !DEBUG
			keys.RemoveAll(it =>
			{
				return it.Name == "AgreedPrivacyPolicyVersion" || it.Name == "AgreedUserAgreementVersion";
			});
#endif
			_ = new SettingsEditorDialog
			{
				SettingKeys = keys,
				Settings = this.Application.PersistentState,
			}.ShowDialog(this);
		}


		// Find tab item for specific session.
		TabItem? FindSessionTabItem(Session session)
		{
			foreach (var candidate in this.tabItems)
			{
				if (candidate is { } tabItem && tabItem.DataContext == session)
					return tabItem;
			}
			return null;
		}


		// Find SessionView for specific session.
		public SessionView? FindSessionView(Session session) => 
			this.FindSessionTabItem(session)?.Content as SessionView;


		/// <summary>
		/// Check whether at least 2 sessions are available in the window or not.
		/// </summary>
		public bool HasMultipleSessions => this.GetValue(HasMultipleSessionsProperty);


		/// <summary>
		/// Login to Azure.
		/// </summary>
		public void LoginToAzure()
		{ }
		

		/// <summary>
		/// Logout from Azure,
		/// </summary>
		public void LogoutFromAzure()
		{ }


		/// <summary>
		/// Move current session to new workspace.
		/// </summary>
		public void MoveCurrentSessionToNewWorkspace()
		{
			if (this.tabControl.SelectedItem is TabItem tabItem)
				_ = this.MoveSessionToNewWorkspace(tabItem);
		}


		// Move given session to new workspace.
		async Task MoveSessionToNewWorkspace(TabItem tabItem)
        {
			// check state
			if (tabItem.DataContext is not Session session)
				return;

			// create new window
			if (!await this.Application.ShowMainWindowAsync(newWindow =>
            {
				if (newWindow.DataContext is Workspace newWorkspace)
					MoveSessionToNewWorkspace(session, newWorkspace);
			}))
			{
				this.Logger.LogError("Unable to create new main window for session to be moved");
			}
        }


		/// <summary>
		/// Move given session to new workspace.
		/// </summary>
		public static void MoveSessionToNewWorkspace(Session session, Workspace newWorkspace)
		{
			// find empty session
			var emptySession = newWorkspace.Sessions.FirstOrDefault();

			// transfer session
			newWorkspace.AttachSession(0, session);
			newWorkspace.ActiveSession = session;

			// close empty session
			if (emptySession != null)
				_ = newWorkspace.DetachAndCloseSession(emptySession);
		}


		/// <summary>
		/// Command to move given session to new workspace.
		/// </summary>
		public ICommand MoveSessionToNewWorkspaceCommand { get; }


		// Called when property of active session changed.
		void OnActiveSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			switch (e.PropertyName)
			{
				case nameof(Session.HasAllDataSourceErrors):
				case nameof(Session.IsLogsReadingPaused):
				case nameof(Session.IsProcessingLogs):
				case nameof(Session.IsReadingLogs):
				case nameof(Session.IsWaitingForDataSources):
					this.updateSysTaskBarAction.Schedule();
					break;
				case nameof(Session.IsEmbeddedScriptLogDataSourceProvider):
					this.UpdateToolMenuItems();
					break;
			}
		}


		/// <inheritdoc/>
		protected override void OnApplicationPropertyChanged(PropertyChangedEventArgs e)
		{
			// call base
			base.OnApplicationPropertyChanged(e);

			// update icons of native menu items
			if (e.PropertyName is nameof(IULogViewerApplication.EffectiveThemeMode) or nameof(IULogViewerApplication.SystemThemeMode))
				this.SynchronizationContext.Post(this.UpdateNativeMenuItemIcons);
		}


		// Called when application strings updated.
		void OnApplicationStringsUpdated(object? sender, EventArgs e)
		{
			this.areNativeMenuItemHeadersRefreshNeeded = !this.IsActive;
			this.UpdateToolMenuItems();
		}


        // Attach to view-model.
        protected override void OnAttachToViewModel(Workspace workspace)
		{
			// call base
			base.OnAttachToViewModel(workspace);

			// add event handlers
			workspace.PropertyChanged += this.OnWorkspacePropertyChanged;
			((INotifyCollectionChanged)workspace.Sessions).CollectionChanged += this.OnSessionsChanged;

			// create session tabs
			for (int i = 0, count = workspace.Sessions.Count; i < count; ++i)
			{
				var tabItem = this.CreateTabItemForSession(workspace.Sessions[i]);
				this.tabItems.Insert(i, tabItem);
			}

			// select tab item of active session
			var selectedIndex = (workspace.ActiveSession != null ? workspace.Sessions.IndexOf(workspace.ActiveSession) : -1);
			if (selectedIndex >= 0)
				this.tabControl.SelectedIndex = selectedIndex;
			else
				this.SelectActiveSessionIfNeeded();
			this.SetValue(HasMultipleSessionsProperty, workspace.Sessions.Count > 1);
			this.UpdateCanCloseSessionTabItemsRightOfCurrent();

			// attach to active session
			workspace.ActiveSession?.Let(this.AttachToActiveSession);

			// update system taskbar
			this.updateSysTaskBarAction.Schedule();
		}


		/// <inheritdoc/>
		protected override void OnClosed(EventArgs e)
		{
			// cancel scheduled actions
			this.tabControlSelectionChangedAction.Cancel();

			// stop stopwatch
			this.stopwatch.Stop();

			// remove event handlers
			this.Application.ProductManager.ProductActivationChanged -= this.OnProductActivationChanged;

			// cancel activating Pro-version
			if (MainWindowToActivateProVersion == this)
				MainWindowToActivateProVersion = null;
			
			// detach from all SessionViews
			foreach (var tokens in this.sessionViewPropertyObserverTokens.Values)
			{
				foreach (var token in tokens)
					token.Dispose();
			}
			this.sessionViewPropertyObserverTokens.Clear();
			
			// detach from application
			this.Application.StringsUpdated -= this.OnApplicationStringsUpdated;
			
			// [Workaround] Remove bindings to window to prevent window leakage
			if (Platform.IsMacOS) 
			{
				NativeMenu.GetMenu(this)?.Let(menu =>
				{
					foreach (var item in menu.Items)
					{
						if (item is NativeMenuItem menuItem)
							this.DisposeNativeMenuItem(menuItem);
					}
					menu.Items.Clear();
				});
			}

			// call base
			base.OnClosed(e);
		}


		// Detach from view-model.
        protected override void OnDetachFromViewModel(Workspace workspace)
		{
			// detach from active session
			this.DetachFromActiveSession();

			// remove event handlers
			workspace.PropertyChanged -= this.OnWorkspacePropertyChanged;
			((INotifyCollectionChanged)workspace.Sessions).CollectionChanged -= this.OnSessionsChanged;

			// remove session tab items
			for (var i = this.tabItems.Count - 2; i >= 0; --i)
			{
				this.DisposeSessionTabItem(this.tabItems[i].AsNonNull());
				this.tabItems.RemoveAt(i);
			}
			this.SetValue(HasMultipleSessionsProperty, false);
			this.SetValue(CanCloseSessionTabItemsRightOfCurrentProperty, false);

			// update system taskbar
			this.updateSysTaskBarAction.Execute();

			// call base
			base.OnDetachFromViewModel(workspace);
		}


		// Called when drag leave tab item.
		void OnDragLeaveTabItem(object? sender, TabItemEventArgs e)
		{
			if (e.Item is not TabItem tabItem)
				return;
			ItemInsertionIndicator.SetInsertingItemAfter(tabItem, false);
			ItemInsertionIndicator.SetInsertingItemBefore(tabItem, false);
		}


		// Called when drag over.
		void OnDragOverTabItem(object? sender, DragOnTabItemEventArgs e)
		{
			// check state
			if (e.Handled || e.Item is not TabItem tabItem)
				return;
			if (this.HasDialogs)
			{
				e.DragEffects = DragDropEffects.None;
				return;
			}
			
			// setup
			e.DragEffects = DragDropEffects.None;
			e.Handled = true;

			// handle file dragging
			if(e.DataTransfer.HasFiles) // [Workaround] Prevent NRE when dragging without files on macOS
			{
				// select tab item
				if (e.ItemIndex < this.tabItems.Count - 1)
					this.tabControl.SelectedIndex = e.ItemIndex;

				// complete
				e.DragEffects = DragDropEffects.Copy;
				return;
			}

			// handle session dragging
			if (e.DataTransfer.TryGetGCHandle(DraggingSessionFormat, out var sessionHandle) 
			    && sessionHandle.Target is Session session
				&& e.ItemIndex < this.tabItems.Count - 1)
			{
				// find source position
				var workspace = (Workspace)session.Owner.AsNonNull();
				var srcIndex = workspace.Sessions.IndexOf(session);
				if (srcIndex < 0)
					return;
				
				// select target position
				var targetIndex = e.PointerPosition.X <= e.HeaderVisual.Bounds.Width / 2
					? e.ItemIndex
					: e.ItemIndex + 1;
				
				// update insertion indicator
				if (workspace != this.DataContext
					|| (srcIndex != targetIndex && srcIndex + 1 != targetIndex))
				{
					var insertAfter = (targetIndex != e.ItemIndex);
					ItemInsertionIndicator.SetInsertingItemAfter(tabItem, insertAfter);
					ItemInsertionIndicator.SetInsertingItemBefore(tabItem, !insertAfter);
				}
				else
				{
					ItemInsertionIndicator.SetInsertingItemAfter(tabItem, false);
					ItemInsertionIndicator.SetInsertingItemBefore(tabItem, false);
				}
				
				// complete
				this.tabControl.ScrollHeaderIntoView(e.ItemIndex);
				e.DragEffects = DragDropEffects.Move;
			}
		}


		// Called when dropped.
		void OnDropOnTabItem(object? sender, DragOnTabItemEventArgs e) =>
			_ = this.OnDropOnTabItemAsync(e);
		async Task OnDropOnTabItemAsync(DragOnTabItemEventArgs e)
		{
			// check state
			if (e.Handled || e.Item is not TabItem tabItem)
				return;
			
			// clear insertion indicators
			ItemInsertionIndicator.SetInsertingItemAfter(tabItem, false);
			ItemInsertionIndicator.SetInsertingItemBefore(tabItem, false);
			
			// drop files
			if (e.DataTransfer.HasFiles) // [Workaround] Prevent NRE when dragging without files on macOS
			{
				// find tab and session view
				var sessionView = Global.Run(() =>
				{
					if (e.ItemIndex < this.tabItems.Count - 1)
						return this.tabItems[e.ItemIndex].Content as SessionView;
					if (this.DataContext is not Workspace workspace)
						return null;
					var session = workspace.CreateAndAttachSession();
					workspace.ActiveSession = session;
					return this.FindSessionView(session);
				});
				if (sessionView == null)
					return;

				// drop to session view
				await sessionView.DropAsync(e.KeyModifiers, e.DataTransfer);

				// complete
				e.Handled = true;
				return;
			}

			// drop session
			if (e.DataTransfer.TryGetGCHandle(DraggingSessionFormat, out var sessionHandle)
			    && sessionHandle.Target is Session session
				&& e.ItemIndex < this.tabItems.Count - 1)
			{
				// find source position
				var srcWorkspace = (Workspace)session.Owner.AsNonNull();
				var srcIndex = srcWorkspace.Sessions.IndexOf(session);
				if (srcIndex < 0)
					return;
				
				// select target position
				var targetIndex = e.PointerPosition.X <= e.HeaderVisual.Bounds.Width / 2
					? e.ItemIndex
					: e.ItemIndex + 1;
				
				// move session
				if (srcWorkspace == this.DataContext)
				{
					if (srcIndex != targetIndex && srcIndex + 1 != targetIndex)
					{
						if (srcIndex < targetIndex)
						{
							this.Logger.LogTrace("Move session from position {src} to {dest} in same workspace", srcIndex, targetIndex - 1);
							using var _ = this.tabControl.EnterMovingItemScope(srcIndex, targetIndex - 1);
							this.tabControl.SelectedIndex = targetIndex - 1; // [Workaround] prevent unexpected content flickering in tab
							srcWorkspace.MoveSession(srcIndex, targetIndex - 1);
						}
						else
						{
							this.Logger.LogTrace("Move session from position {src} to {dest} in same workspace", srcIndex, targetIndex);
							using var _ = this.tabControl.EnterMovingItemScope(srcIndex, targetIndex);
							this.tabControl.SelectedIndex = targetIndex; // [Workaround] prevent unexpected content flickering in tab
							srcWorkspace.MoveSession(srcIndex, targetIndex);
						}
					}
				}
				else if (this.DataContext is Workspace targetWorkspace)
				{
					// attach to target workspace
					this.Logger.LogTrace("Move session from position {src} to {dest} between workspaces", srcIndex, targetIndex - 1);
					using var _ = this.tabControl.EnterMovingItemScope(srcIndex, targetIndex);
					this.tabControl.SelectedIndex = targetIndex; // [Workaround] prevent unexpected content flickering in tab
					targetWorkspace.AttachSession(targetIndex, session);
					targetWorkspace.ActiveSession = session;
				}

				// [Workaround] Sometimes the content of tab item will be gone after moving tab item
				(this.Content as Control)?.Let(it =>
				{
					var margin = it.Margin;
					it.Margin = new(0, 0, 0, -1);
					this.SynchronizationContext.Post(() => it.Margin = margin);
				});

				// complete
				e.Handled = true;
			}
		}


		// Called when all initial dialogs of AppSuite closed.
        protected override void OnInitialDialogsClosed()
        {
            base.OnInitialDialogsClosed();
			_ = this.ShowULogViewerInitialDialogs();
        }


		// Called when user selected a log profile.
#pragma warning disable IDE0051
		void OnLogProfileSelected(LogProfileSelectionContextMenu _, LogProfile logProfile)
		{
			if (this.DataContext is not Workspace workspace)
				return;
			var session = workspace.CreateAndAttachSession();
			var sessionView = this.FindSessionView(session);
			workspace.ActiveSession = session;
			sessionView?.SetLogProfileAsync(logProfile);
		}
#pragma warning restore IDE0051


		// Called when clicking native menu item.
		void OnNativeMenuItemClick(object? sender, EventArgs e)
		{
			if ((sender as NativeMenuItem)?.CommandParameter is not string parameter)
				return;
		}


		/// <inheritdoc/>
		protected override async Task<bool> OnNotifyReactivatingProVersionNeededAsync()
		{
			await this.ShowReactivatingProVersionHintDialogAsync();
			return await base.OnNotifyReactivatingProVersionNeededAsync();
		}


		/// <inheritdoc/>
		protected override void OnOpened(EventArgs e)
		{
			// call base
			base.OnOpened(e);

			// add event handlers
			this.Application.ProductManager.ProductActivationChanged += this.OnProductActivationChanged;
			this.UpdateToolMenuItems();

			// setup for demo
#if DEMO
			this.SynchronizationContext.Post(() =>
			{
				this.WindowState = WindowState.Normal;
				(this.Screens.ScreenFromWindow(this.PlatformImpl) ?? this.Screens.Primary)?.Let(screen =>
				{
					var workingArea = screen.WorkingArea;
					var w = (workingArea.Width * 0.95) / 4;
					var h = (workingArea.Height * 0.95) / 3;
					var u = Math.Min(w, h);
					var sysDecorSizes = this.GetSystemDecorationSizes();
					if (Platform.IsNotMacOS)
						u /= screen.PixelDensity;
					this.Width = u * 4;
					this.Height = this.ExtendClientAreaToDecorationsHint
						? u * 3
						: u * 3 - sysDecorSizes.Top - sysDecorSizes.Bottom;
				});
			});
#endif
		}
		
		
		// Called to preview key down.
		void OnPreviewKeyDown(object? sender, KeyEventArgs e)
		{
			// handle key event for combo keys
			var isCtrlPressed = Platform.IsMacOS
				? (e.KeyModifiers & KeyModifiers.Meta) != 0
				: (e.KeyModifiers & KeyModifiers.Control) != 0;
			if (isCtrlPressed)
			{
				switch (e.Key)
				{
					case Key.Left:
						if (Platform.IsNotMacOS || e.Source is not TextBox)
						{
							if (this.tabItems.Count > 2)
							{
								if (this.tabControl.SelectedIndex > 0)
									--this.tabControl.SelectedIndex;
								else
									this.tabControl.SelectedIndex = this.tabItems.Count - 2;
							}
							e.Handled = true;
						}
						break;
					case Key.N:
						if (Platform.IsNotMacOS) // Will be handled by native menu
						{
							this.CreateMainWindow();
							e.Handled = true;
						}
						break;
					case Key.Right:
						if (Platform.IsNotMacOS || e.Source is not TextBox)
						{
							if (this.tabItems.Count > 2)
							{
								if (this.tabControl.SelectedIndex < this.tabItems.Count - 2)
									++this.tabControl.SelectedIndex;
								else
									this.tabControl.SelectedIndex = 0;
							}
							e.Handled = true;
						}
						break;
					case Key.T:
						if (Platform.IsNotMacOS) // Will be handled by native menu
						{
							this.CreateTabItem();
							e.Handled = true;
						}
						break;
					case Key.Tab:
						if (this.tabItems.Count > 2)
						{
							var index = this.tabControl.SelectedIndex;
							if ((e.KeyModifiers & KeyModifiers.Shift) == 0)
							{
								++index;
								if (index >= this.tabItems.Count - 1)
									index = 0;
							}
							else
							{
								--index;
								if (index < 0)
									index = this.tabItems.Count - 2;
							}
							this.tabControl.SelectedIndex = index;
						}
						e.Handled = true;
						break;
					case Key.W:
						if (Platform.IsNotMacOS) // Will be handled by native menu
						{
							this.CloseCurrentSessionTabItem();
							e.Handled = true;
						}
						break;
				}
			}
			
			// dispatch to SessionView
			((this.tabControl.SelectedItem as TabItem)?.Content as SessionView)?.OnPreviewKeyDown(e);
		}
        
        
		// Called to preview key up.
		void OnPreviewKeyUp(object? sender, KeyEventArgs e)
		{
			// dispatch to SessionView
			((this.tabControl.SelectedItem as TabItem)?.Content as SessionView)?.OnPreviewKeyUp(e);
		}


		// Called when product activation state changed.
		void OnProductActivationChanged(IProductManager productManager, string productId, bool isActivated)
		{
			if (productId != Products.Professional)
				return;
			this.UpdateToolMenuItems();
		}


		/// <inheritdoc/>
		protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
		{
			base.OnPropertyChanged(change);
			if (change.Property == IsActiveProperty && this.areNativeMenuItemHeadersRefreshNeeded)
			{
				this.areNativeMenuItemHeadersRefreshNeeded = false;
				this.RefreshNativeMenuItemHeaders();
			}
		}


		// Called when list of session changed.
        void OnSessionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
		{
			if (this.DataContext is not Workspace workspace)
				return;
			switch(e.Action)
			{
				case NotifyCollectionChangedAction.Add:
					{
						var startIndex = e.NewStartingIndex;
						var newSessions = e.NewItems.AsNonNull();
						for (var i = 0; i < newSessions.Count; ++i)
							this.tabItems.Insert(startIndex + i, this.CreateTabItemForSession((Session)newSessions[i].AsNonNull()));
					}
					break;
				case NotifyCollectionChangedAction.Move:
					this.tabItems.Move(e.OldStartingIndex, e.NewStartingIndex);
					break;
				case NotifyCollectionChangedAction.Remove:
					{
						var startIndex = e.OldStartingIndex;
						var count = e.OldItems.AsNonNull().Count;
						for (var i = count - 1; i >= 0; --i)
						{
							this.DisposeSessionTabItem(this.tabItems[startIndex + i].AsNonNull());
							var startTime = this.stopwatch.IsRunning ? this.stopwatch.ElapsedMilliseconds : 0;
							this.tabItems.RemoveAt(startIndex + i);
							if (startTime > 0)
								this.Logger.LogTrace("[Performance] Took {duration} ms to remove tab from position {index}", this.stopwatch.ElapsedMilliseconds - startTime, startIndex + i);
						}
						if (workspace.Sessions.IsEmpty() && this.HasMultipleMainWindows)
						{
							this.Logger.LogWarning("Close window because all sessions were closed");
							this.Close();
						}
						else
							this.SynchronizationContext.Post(this.SelectActiveSessionIfNeeded);
					}
					break;
				default:
					throw new InvalidOperationException($"Unsupported changed of list of Sessions: {e.Action}.");
			}
			this.SetValue(HasMultipleSessionsProperty, workspace.Sessions.Count > 1);
			this.UpdateCanCloseSessionTabItemsRightOfCurrent();
		}


		// Called when selection of tab control has been changed.
		void OnTabControlSelectionChanged()
		{
			if (this.DataContext is not Workspace workspace)
				return;
			var index = this.tabControl.SelectedIndex;
			if (index == this.tabItems.Count - 1)
				this.CreateTabItem();
			else
			{
				this.Logger.LogTrace("Switch to session at position {index}", index);
				workspace.ActiveSession = (Session)(this.tabItems[index].AsNonNull()).DataContext.AsNonNull();
			}
			this.focusOnTabItemContentAction.Schedule();
			this.UpdateCanCloseSessionTabItemsRightOfCurrent();
			this.UpdateToolMenuItems();
		}


		// Called when tab item dragged.
		void OnTabItemDragged(object? sender, TabItemDraggedEventArgs e)
		{
			// dragging is not supported properly on Linux
			if (Platform.IsLinux)
				return;

			// get session
			if ((e.Item as TabItem)?.DataContext is not Session session)
				return;
			
			this.Logger.LogTrace("Start dragging session");
			
			// prepare dragging data
			var data = new DataTransfer();
			var sessionHandle = GCHandle.Alloc(session, GCHandleType.Weak);
			data.Add(DraggingSessionFormat, sessionHandle);

			// start dragging session
			DragDrop.DoDragDropAsync(e.PointerPressedEventArgs, data, DragDropEffects.Move).GetAwaiter().UnsafeOnCompleted(() => sessionHandle.Free());
		}


		// Called when property of workspace has been changed.
		void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (sender is not Workspace workspace || this.DataContext != workspace)
				return;
			if (e.PropertyName == nameof(Workspace.ActiveSession))
			{
				var activeSession = workspace.ActiveSession;
				var index = (activeSession != null ? workspace.Sessions.IndexOf(activeSession) : -1);
				if (index >= 0)
				{
					this.tabControl.SelectedIndex = index;
					this.AttachToActiveSession(activeSession.AsNonNull());
				}
				else
				{
					this.SynchronizationContext.Post(this.SelectActiveSessionIfNeeded);
					this.DetachFromActiveSession();
				}
			}
		}
		
		
		// Refresh headers of native menu items.
		// [Workaround] Header of first level menu items won't be refreshed when window is inactive
		void RefreshNativeMenuItemHeaders()
		{
			if (NativeMenu.GetMenu(this) is not { } nativeMenu)
				return;
			var menuItems = nativeMenu.Items.ToArray();
			if (menuItems.IsEmpty())
				return;
			nativeMenu.Items.Clear();
			this.SynchronizationContext.PostDelayed(() => nativeMenu.Items.AddAll(menuItems), 500);
		}


		// Select an active session if needed.
		void SelectActiveSessionIfNeeded()
		{
			if (this.DataContext is not Workspace workspace)
				return;
			if (workspace.ActiveSession != null && workspace.Sessions.IndexOf(workspace.ActiveSession) >= 0)
				return;
			workspace.ActiveSession = workspace.Sessions.IsNotEmpty() 
				? workspace.Sessions[0] 
				: workspace.CreateAndAttachSession();
		}


		// Select log profile and set if current session has no log profile.
		void SelectAndSetLogProfile()
		{
			// check state
			if (this.IsClosed || this.HasDialogs || !this.AreInitialDialogsClosed || !this.areULogViewerInitialDialogsShown)
				return;
			if (this.DataContext is not Workspace workspace)
				return;
			var sessionView = workspace.ActiveSession?.Let(it =>
				this.FindSessionView(it));
			if (sessionView?.AreAllTutorialsShown == false 
				|| sessionView?.IsHandlingSelectedFiles == true)
			{
				return;
			}

			// select and set log profile
			workspace.ActiveSession?.Let(it =>
			{
				if (it.LogProfile == null
					&& this.Settings.GetValueOrDefault(SettingKeys.SessionInitLogProfileSelectionMode) == SessionInitLogProfileSelectionMode.Manual
					&& !this.HasDialogs)
				{
					this.FindSessionView(it)?.SelectAndSetLogProfileAsync();
				}
			});
		}


		/// <summary>
		/// Set title of current session.
		/// </summary>
		public void SetCurrentCustomSessionTitle()
		{
			if (this.tabControl.SelectedItem is TabItem tabItem)
				_ = this.SetCustomSessionTitle(tabItem);
		}


		// Set title of session.
		async Task SetCustomSessionTitle(TabItem tabItem)
		{
			// find index and session
			if (tabItem.DataContext is not Session session)
				return;

			// select name
			var title = await new TextInputDialog()
			{
				InitialText = session.CustomTitle,
				MaxTextLength = 128,
				Message = this.GetResourceObservable("String/MainWindow.SetCustomSessionTitle.Message"),
			}.ShowDialog(this);
			if (string.IsNullOrWhiteSpace(title))
				return;

			// set title
			session.CustomTitle = title;
		}


		/// <summary>
		/// Command to set title of session.
		/// </summary>
		/// 
		public ICommand SetCustomSessionTitleCommand { get; }


		// Show promotion dialog of automatic log profile matching if it has not been shown for the current promotion version.
		// Returns true if the dialog was shown, false otherwise.
		async Task<bool> ShowLogProfileMatchingPromotionIfNeededAsync()
		{
			// guard against re-entry, closed window, and already-shown
			if (this.IsClosed || IsLogProfileMatchingPromotionDialogShown)
				return false;
			var saved = this.PersistentState.GetValueOrDefault(LogProfileMatchingPromotionShownForVersionKey);
			if (Version.TryParse(saved, out var savedVersion) && savedVersion >= App.LogProfileMatchingPromotionVersion)
				return false;

			// a new user has no previous behavior to be surprised by, and a user whose new tab starts without the specific log profile is introduced to the feature by the tutorial anchored on the button of selecting log files, mark the promotion as shown without showing it
			if (this.Application.IsFirstLaunch
				|| (string.IsNullOrEmpty(this.Settings.GetValueOrDefault(SettingKeys.InitialLogProfile))
					&& this.Settings.GetValueOrDefault(SettingKeys.SessionInitLogProfileSelectionMode) == SessionInitLogProfileSelectionMode.Auto))
			{
				this.PersistentState.SetValue(LogProfileMatchingPromotionShownForVersionKey, App.LogProfileMatchingPromotionVersion.ToString());
				return false;
			}

			// defer until no other dialog is open so the promotion is not stacked on top of another dialog
			if (this.HasDialogs)
				await this.WaitForPropertyChangeAsync(HasDialogsProperty, false);
			if (this.IsClosed || IsLogProfileMatchingPromotionDialogShown)
				return false;

			// show the promotion dialog
			IsLogProfileMatchingPromotionDialogShown = true;
			var result = await new MessageDialog
			{
				Buttons = MessageDialogButtons.OKCancel,
				CustomCancelText = this.Application.GetObservableString("Common.OK"),
				CustomIcon = this.Application.FindResourceOrDefault<IImage?>("Image/Icon.Lightbulb.Colored.Gradient"),
				CustomOKText = this.Application.GetObservableString("LogProfileMatchingPromotionDialog.OpenOptions"),
				Icon = MessageDialogIcon.Custom,
				Message = this.Application.GetObservableString("LogProfileMatchingPromotionDialog.Message"),
				Title = this.Application.GetObservableString("LogProfileMatchingPromotionDialog.Title"),
			}.ShowDialog(this);

			// persist that the promotion has been shown for the current version
			this.PersistentState.SetValue(LogProfileMatchingPromotionShownForVersionKey, App.LogProfileMatchingPromotionVersion.ToString());

			// open the log operations section of the application options if requested
			if (result == MessageDialogResult.OK && !this.IsClosed)
				await this.Application.ShowApplicationOptionsDialogAsync(AppOptionsDialog.LogProfileMatchingSection);
			return true;
		}


		// Show dialog to notify user that reactivating Pro-version may be needed.
		Task<bool> ShowReactivatingProVersionHintDialogAsync() =>
			Task.FromResult(false);


		/// <summary>
		/// Show dialog to manage script log data source providers.
		/// </summary>
		public void ShowScriptLogDataSourceProvidersDialog() =>
			_ = new ScriptLogDataSourceProvidersDialog().ShowDialog(this);
		

		/// <summary>
		/// Show tutorial of using add tab button to select log profile if needed.
		/// </summary>
		/// <param name="dismissed">Action when tutorial dismissed.</param>
		/// <param name="requestSkippingAllTutorials">Action when user request skipping all tutorials.</param>
		/// <returns>True if tutorial is being shown.</returns>
		public bool ShowTutorialOfUsingAddTabButtonToSelectLogProfile(Action? dismissed, Action? requestSkippingAllTutorials)
		{
			this.VerifyAccess();
			if (this.PersistentState.GetValueOrDefault(IsUsingAddTabButtonToSelectLogProfileTutorialShownKey))
				return false;
			if (this.tabItems.IsEmpty())
				return false;
			if (this.tabItems.Last().Header is not Control button)
				return false;
			return this.ShowTutorial(new Tutorial().Also(it =>
			{
				it.Anchor = button;
				it.Bind(Tutorial.DescriptionProperty, this.GetResourceObservable("String/MainWindow.Tutorial.UseAddTabButtonToSelectLogProfile"));
				it.Dismissed += (_, _) => 
				{
					this.PersistentState.SetValue(IsUsingAddTabButtonToSelectLogProfileTutorialShownKey, true);
					dismissed?.Invoke();
				};
				it.Icon = (IImage?)this.FindResource("Image/Icon.Lightbulb.Colored.Gradient");
				it.SkippingAllTutorialRequested += (_, _) => 
				{
					this.SkipAllTutorials();
					requestSkippingAllTutorials?.Invoke();
				};
			}));
		}


		// Show ULogViewer specific initial dialogs.
		async Task ShowULogViewerInitialDialogs()
		{
			// check state
			if (this.IsClosed || this.Application.IsShutdownStarted)
				return;
			
			// reactivating Pro-version needed
			if (await this.ShowReactivatingProVersionHintDialogAsync())
			{
				this.SynchronizationContext.Post(this.ShowULogViewerInitialDialogs);
				return;
			}

			// hint for refreshing application icon on macOS
			var appVersion = this.Application.Assembly.GetName().Version;
			var prevVersion = this.Application.PreviousVersion;
			if (Platform.IsMacOS 
			    && appVersion?.Major == 4
				&& !this.Application.IsFirstLaunch
				&& !IsRefreshingAppIconOnMacOSHintDialogShown)
			{
				if ((prevVersion?.Major).GetValueOrDefault() < 4)
				{
					IsRefreshingAppIconOnMacOSHintDialogShown = true;
					var result = await new MessageDialog
					{
						Buttons = MessageDialogButtons.YesNo,
						Icon = MessageDialogIcon.Information,
						Message = this.Application.GetObservableString("MainWindow.RefreshingAppIconOnMacOSHint"),
					}.ShowDialog(this);
					if (result == MessageDialogResult.Yes)
						Platform.OpenLink("https://carinastudio.net/ULogViewer/InstallAndUpgrade#Upgrade");
					this.SynchronizationContext.Post(this.ShowULogViewerInitialDialogs);
					return;
				}
			}

			// suggestion of using built-in font
			if (!this.PersistentState.GetValueOrDefault(IsBuiltInFontSuggestionShownKey))
			{
				this.PersistentState.SetValue(IsBuiltInFontSuggestionShownKey, true);
				var logFontFamily = this.Settings.GetValueOrDefault(SettingKeys.LogFontFamily);
				if (!this.Application.IsFirstLaunch 
					&& logFontFamily != SettingKeys.LogFontFamily.DefaultValue
					&& logFontFamily != SettingKeys.DefaultLogFontFamily)
				{
					var result = await new MessageDialog
					{
						Buttons = MessageDialogButtons.YesNo,
						CustomIcon = this.FindResource("Image/Icon.Fonts") as IImage,
						Icon = MessageDialogIcon.Custom,
						Message = new FormattedString().Also(it =>
						{
							it.Arg1 = SettingKeys.DefaultLogFontFamily;
							it.Bind(FormattedString.FormatProperty, this.GetResourceObservable("String/MainWindow.ConfirmUsingBuiltInFontAsLogFont"));
						}),
					}.ShowDialog(this);
					if (result == MessageDialogResult.Yes)
						this.Settings.ResetValue(SettingKeys.LogFontFamily);
					this.SynchronizationContext.Post(this.ShowULogViewerInitialDialogs);
					return;
				}
			}

			// promotion of automatic log profile matching for users who are upgrading
			if (await this.ShowLogProfileMatchingPromotionIfNeededAsync())
			{
				this.SynchronizationContext.Post(this.ShowULogViewerInitialDialogs);
				return;
			}

			// all dialogs were shown
			this.areULogViewerInitialDialogsShown = true;
			this.selectAndSetLogProfileAction.Schedule();
		}


		/// <summary>
		/// Request skipping all tutorials.
		/// </summary>
		public void SkipAllTutorials()
		{
			this.PersistentState.SetValue(IsUsingAddTabButtonToSelectLogProfileTutorialShownKey, true);
		}


		/// <summary>
		/// Take single memory snapshot.
		/// </summary>
		public void TakeMemorySnapshot() =>
			_ = ((App) this.Application).TakeMemorySnapshotAsync(this);


		// Update whether at least one tab item is at the right of current tab item or not, the last tab item is the one for creating tab item.
		void UpdateCanCloseSessionTabItemsRightOfCurrent()
		{
			var index = this.tabControl.SelectedIndex;
			this.SetValue(CanCloseSessionTabItemsRightOfCurrentProperty, index >= 0 && index < this.tabItems.Count - 2);
		}


		// Update whether the menu item of closing tab items at the right of the tab item of given session is enabled or not.
		void UpdateCloseTabsRightMenuItem(ContextMenu contextMenu, Session session)
		{
			var index = this.FindSessionTabItem(session) is { } tabItem ? this.tabItems.IndexOf(tabItem) : -1;
			foreach (var menuItem in contextMenu.Items.OfType<MenuItem>())
			{
				if (menuItem.Name == "closeTabsRightMenuItem")
					menuItem.IsEnabled = index >= 0 && index < this.tabItems.Count - 2;
			}
		}


		// Update icons of native menu items to match the theme mode.
		void UpdateNativeMenuItemIcons()
		{
			// check platform
			if (!Platform.IsMacOS)
				return;

			// create icons
			var app = this.Application;
			var resources = this.Resources;
			var newIcons = new Dictionary<object, Bitmap>();
			foreach (var resourceName in NativeMenuItemIconResourceNames)
			{
				if (app.FindResourceOrDefault<IImage>($"Image/{resourceName}") is not { } image)
					continue;
				var key = $"Bitmap/{resourceName}";
				var icon = image.ToNativeMenuItemIcon();
				if (resources.TryGetValue(key, out var oldIcon) && oldIcon is not null)
					newIcons[oldIcon] = icon;
				resources[key] = icon;
			}

			// replace icons of native menu items which were created before
			void ReplaceIcons(NativeMenu menu)
			{
				foreach (var item in menu.Items)
				{
					if (item is not NativeMenuItem menuItem)
						continue;
					if (menuItem.Icon is not null && newIcons.TryGetValue(menuItem.Icon, out var icon))
						menuItem.Icon = icon;
					menuItem.Menu?.Let(ReplaceIcons);
				}
			}
			if (newIcons.IsNotEmpty())
				NativeMenu.GetMenu(this)?.Let(ReplaceIcons);
		}


		// Update menu items of tools.
		void UpdateToolMenuItems()
		{ }
	}
}
