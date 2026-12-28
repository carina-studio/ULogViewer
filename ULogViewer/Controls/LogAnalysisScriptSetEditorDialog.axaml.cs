using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using CarinaStudio.AppSuite.Controls;
using CarinaStudio.Configuration;
using CarinaStudio.Threading;
using CarinaStudio.ULogViewer.Logs.Profiles;
using CarinaStudio.ULogViewer.ViewModels.Analysis.Scripting;
using CarinaStudio.Windows.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CarinaStudio.AppSuite.Data;
using CarinaStudio.AppSuite.Scripting;
using Microsoft.Extensions.Logging;
using System.Threading;

namespace CarinaStudio.ULogViewer.Controls;

/// <summary>
/// Dialog to edit log analysis script set.
/// </summary>
class LogAnalysisScriptSetEditorDialog : Dialog<IULogViewerApplication>
{
	// Static fields.
	static readonly DirectProperty<LogAnalysisScriptSetEditorDialog, Uri?> AnalysisScriptDocumentUriProperty = AvaloniaProperty.RegisterDirect<LogAnalysisScriptSetEditorDialog, Uri?>(nameof(AnalysisScriptDocumentUri), d => d.analysisScriptDocumentUri);
	static readonly Dictionary<LogAnalysisScriptSet, LogAnalysisScriptSetEditorDialog> Dialogs = new();
	static readonly SettingKey<bool> DonotShowRestrictionsWithNonProVersionKey = new("LogAnalysisScriptSetEditorDialog.DonotShowRestrictionsWithNonProVersion");
	static readonly StyledProperty<bool> IsEmbeddedScriptSetProperty = AvaloniaProperty.Register<LogAnalysisScriptSetEditorDialog, bool>(nameof(IsEmbeddedScriptSet));
	static readonly DirectProperty<LogAnalysisScriptSetEditorDialog, bool> IsNewScriptSetProperty = AvaloniaProperty.RegisterDirect<LogAnalysisScriptSetEditorDialog, bool>(nameof(IsNewScriptSet), d => d.isNewScriptSet);
	static readonly DirectProperty<LogAnalysisScriptSetEditorDialog, Uri?> SetupScriptDocumentUriProperty = AvaloniaProperty.RegisterDirect<LogAnalysisScriptSetEditorDialog, Uri?>(nameof(SetupScriptDocumentUri), d => d.setupScriptDocumentUri);


	// Fields.
#pragma warning disable CS0649
	Uri? analysisScriptDocumentUri;
#pragma warning restore CS0649
	readonly ToggleSwitch contextBasedToggleSwitch;
#pragma warning disable CS0649
	string? fileNameToSave;
#pragma warning restore CS0649
	readonly LogProfileIconColorComboBox iconColorComboBox;
	readonly LogProfileIconComboBox iconComboBox;
	bool isNewScriptSet;
	bool isRequestingEnablingRunningScript;
	readonly TextBox nameTextBox;
	LogAnalysisScriptSet? scriptSetToEdit;
#pragma warning disable CS0649
	Uri? setupScriptDocumentUri;
#pragma warning restore CS0649


	/// <summary>
	/// Initialize new <see cref="LogAnalysisScriptSetEditorDialog"/> instance.
	/// </summary>
	public LogAnalysisScriptSetEditorDialog()
	{
		this.ApplyCommand = new Command(async() => await this.ApplyAsync(false));
		this.CompleteEditingCommand = new Command(this.CompleteEditing);
		AvaloniaXamlLoader.Load(this);
		if (Platform.IsLinux)
			this.WindowStartupLocation = WindowStartupLocation.Manual;
		this.contextBasedToggleSwitch = this.Get<ToggleSwitch>(nameof(contextBasedToggleSwitch));
		this.iconColorComboBox = this.Get<LogProfileIconColorComboBox>(nameof(iconColorComboBox));
		this.iconComboBox = this.Get<LogProfileIconComboBox>(nameof(iconComboBox));
		this.nameTextBox = this.Get<TextBox>(nameof(nameTextBox));
		this.UpdateDocumentUris();
	}


	// URI of document of analysis script.
	public Uri? AnalysisScriptDocumentUri => this.GetValue(AnalysisScriptDocumentUriProperty);
	
	
	// Command to apply current script set.
	public ICommand ApplyCommand { get; }
	
	
	// Apply current script set.
	async Task<LogAnalysisScriptSet?> ApplyAsync(bool willClose)
	{
		// check name
		if (!this.IsEmbeddedScriptSet && string.IsNullOrWhiteSpace(this.nameTextBox.Text))
		{
			this.HintForInput(
				this.Get<ScrollViewer>("contentScrollViewer"),
				this.Get<Control>("nameItem"),
				this.nameTextBox
			);
			return null;
		}
		
		// check compilation error
		//
		
		// create or update script set
		var scriptSet = this.scriptSetToEdit;
		if (scriptSet is null)
		{
			if (!this.isNewScriptSet)
				return null;
			scriptSet = new(this.Application);
		}
		scriptSet.Name = this.nameTextBox.Text?.Trim();
		scriptSet.Icon = this.iconComboBox.SelectedItem.GetValueOrDefault();
		scriptSet.IconColor = this.iconColorComboBox.SelectedItem.GetValueOrDefault();
		scriptSet.IsContextualBased = this.contextBasedToggleSwitch.IsChecked.GetValueOrDefault();
		
		// add script set or save to file
		if (string.IsNullOrEmpty(this.fileNameToSave))
		{
			if (!this.IsEmbeddedScriptSet && !LogAnalysisScriptSetManager.Default.ScriptSets.Contains(scriptSet))
			{
				if (!this.Application.ProductManager.IsProductActivated(Products.Professional)
				    && !LogAnalysisScriptSetManager.Default.CanAddScriptSet)
				{
					await new MessageDialog
					{
						Icon = MessageDialogIcon.Warning,
						Message = this.GetResourceObservable("String/LogAnalysisScriptSetEditorDialog.CannotAddMoreScriptSetWithoutProVersion"),
					}.ShowDialog(this);
					return null;
				}
				LogAnalysisScriptSetManager.Default.AddScriptSet(scriptSet);
			}
		}
		else
		{
			try
			{
				await scriptSet.SaveAsync(this.fileNameToSave, true);
			}
			catch (Exception ex)
			{
				this.Logger.LogError(ex, "Unable to save script set to '{fileName}'", this.fileNameToSave);
				_ = new MessageDialog
				{
					Icon = MessageDialogIcon.Error,
					Message = $"Unable to save script set to '{this.fileNameToSave}'",
				}.ShowDialog(this);
				return null;
			}
		}
		
		// complete
		return scriptSet;
	}


	/// <summary>
	/// Close all window related to given script set.
	/// </summary>
	/// <param name="scriptSet">Script set.</param>
	public static void CloseAll(LogAnalysisScriptSet scriptSet)
	{
		if (!Dialogs.TryGetValue(scriptSet, out var dialog))
			dialog?.Close();
	}


	// Complete editing.
	async Task CompleteEditing()
	{
		var scriptSet = await this.ApplyAsync(true);
		if (scriptSet is not null)
			this.Close(scriptSet);
	}
	
	
	/// <summary>
	/// Command to complete editing.
	/// </summary>
	public ICommand CompleteEditingCommand { get; }


	/// <summary>
	/// Get or set whether the script set is embedded in another container or not.
	/// </summary>
	public bool IsEmbeddedScriptSet
	{
		get => this.GetValue(IsEmbeddedScriptSetProperty);
		init => this.SetValue(IsEmbeddedScriptSetProperty, value);
	}


	/// <summary>
	/// Check whether the editing script is newly created or not.
	/// </summary>
	public bool IsNewScriptSet => this.isNewScriptSet;


	/// <inheritdoc/>
	protected override void OnClosed(EventArgs e)
	{
		if (this.scriptSetToEdit != null 
			&& Dialogs.TryGetValue(this.scriptSetToEdit, out var dialog)
			&& ReferenceEquals(this, dialog))
		{
			Dialogs.Remove(this.scriptSetToEdit);
		}
		base.OnClosed(e);
	}


	/// <inheritdoc/>
	protected override void OnFirstMeasurementCompleted(Size measuredSize)
	{
		// call base
		base.OnFirstMeasurementCompleted(measuredSize);
		
		// setup initial window size and position
		(this.Screens.ScreenFromWindow(this) ?? this.Screens.Primary)?.Let(screen =>
		{
			var workingArea = screen.WorkingArea;
			var widthRatio = this.Application.Configuration.GetValueOrDefault(ConfigurationKeys.LogAnalysisScriptSetEditorDialogInitWidthRatio);
			var heightRatio = this.Application.Configuration.GetValueOrDefault(ConfigurationKeys.LogAnalysisScriptSetEditorDialogInitHeightRatio);
			var scaling = screen.Scaling;
			if (!double.IsFinite(scaling) || scaling <= 0)
				return;
			var left = (workingArea.TopLeft.X + workingArea.Width * (1 - widthRatio) / 2); // in device pixels
			var top = (workingArea.TopLeft.Y + workingArea.Height * (1 - heightRatio) / 2); // in device pixels
			var sysDecorSize = this.GetSystemDecorationSizes();
			this.Position = new((int)(left + 0.5), (int)(top + 0.5));
			this.SynchronizationContext.Post(() =>
			{
				this.Width = (workingArea.Width * widthRatio) / scaling;
				this.Height = ((workingArea.Height * heightRatio) / scaling) - sysDecorSize.Top - sysDecorSize.Bottom;
			}, DispatcherPriority.Send);
		});
	}


	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		_ = this.OnOpenedAsync();
	}
	
	
	// Handle dialog opened asynchronously.
	async Task OnOpenedAsync()
	{
		// check number of script
		if (this.scriptSetToEdit == null
		    && !this.Application.ProductManager.IsProductActivated(Products.Professional))
		{
			if (!LogAnalysisScriptSetManager.Default.CanAddScriptSet)
			{
				this.IsEnabled = false;
				await Task.Delay(300, CancellationToken.None); // [Workaround] need to wait for initial size ready
				if (this.IsOpened)
				{
					await new MessageDialog
					{
						Icon = MessageDialogIcon.Warning,
						Message = this.GetResourceObservable("String/LogAnalysisScriptSetEditorDialog.CannotAddMoreScriptSetWithoutProVersion"),
					}.ShowDialog(this);
					this.SynchronizationContext.PostDelayed(this.Close, 300); // [Workaround] Prevent crashing on macOS.
				}
				return;
			}
			if (!this.PersistentState.GetValueOrDefault(DonotShowRestrictionsWithNonProVersionKey))
			{
				this.IsEnabled = false;
				try
				{
					await Task.Delay(300, CancellationToken.None); // [Workaround] need to wait for initial size ready
					if (this.IsOpened)
					{
						var messageDialog = new MessageDialog
						{
							DoNotAskOrShowAgain = false,
							Icon = MessageDialogIcon.Information,
							Message = this.GetResourceObservable("String/LogAnalysisScriptSetEditorDialog.RestrictionsOfNonProVersion"),
						};
						await messageDialog.ShowDialog(this);
						if (messageDialog.DoNotAskOrShowAgain == true)
							this.PersistentState.SetValue(DonotShowRestrictionsWithNonProVersionKey, true);
					}
				}
				finally
				{
					this.IsEnabled = true;
				}
			}
		}
		
		// try enabling script running and setup initial focus
		void SetupInitialFocus() => this.SynchronizationContext.Post(() =>
		{
			this.nameTextBox.Focus();
		});
		if (this.Settings.GetValueOrDefault(AppSuite.SettingKeys.EnableRunningScript))
			SetupInitialFocus();
		else
		{
			this.SynchronizationContext.PostDelayed(async () => // [Workaround] need to wait for initial size ready
			{
				// enable running script
				await this.RequestEnablingRunningScriptAsync();

				// setup initial focus
				SetupInitialFocus();
			}, 300);
		}
	}


	/// <inheritdoc/>
	protected override void OnOpening(EventArgs e)
	{
		// call base
		base.OnOpening(e);
		
		// show script
		var scriptSet = this.scriptSetToEdit;
		if (scriptSet is not null)
		{
			if (!this.IsEmbeddedScriptSet)
			{
				this.iconColorComboBox.SelectedItem = scriptSet.IconColor;
				this.iconComboBox.SelectedItem = scriptSet.Icon;
				this.nameTextBox.Text = scriptSet.Name;
			}
			this.contextBasedToggleSwitch.IsChecked = scriptSet.IsContextualBased;
		}
		else
		{
			this.iconComboBox.SelectedItem = LogProfileIcon.Analysis;
			this.SetAndRaise(IsNewScriptSetProperty, ref this.isNewScriptSet, true);
			this.contextBasedToggleSwitch.IsChecked = true;
		}
	}


	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		// call base
		base.OnPropertyChanged(change);

		// running script may have been disabled by user through the application options while the editor was inactive
		if (change.Property == IsActiveProperty && this.IsActive)
			_ = this.RequestEnablingRunningScriptAsync();
	}


	/// <summary>
	/// Open online documentation.
	/// </summary>
#pragma warning disable CA1822
	public void OpenDocumentation() =>
		Platform.OpenLink("https://carinastudio.net/ULogViewer/LogAnalysis#LogAnalysisScript");
#pragma warning restore CA1822


	/// <summary>
	/// Open window to show logs generated by running scripts.
	/// </summary>
#pragma warning disable CA1822
	public void OpenScriptLogWindow() => ScriptManager.Default.OpenLogWindow();
#pragma warning restore CA1822


	// Request user to enable running script, close the editor if declined.
	async Task RequestEnablingRunningScriptAsync()
	{
		// check state, a disabled editor is either being closed or not interactive yet
		if (!this.IsOpened || !this.IsEnabled || this.isRequestingEnablingRunningScript || this.Settings.GetValueOrDefault(AppSuite.SettingKeys.EnableRunningScript))
			return;

		// let user decide, the latch is needed because showing the dialog deactivates this window and activating it again requests once more
		this.isRequestingEnablingRunningScript = true;
		if (await new EnableRunningScriptDialog().ShowDialog(this))
		{
			// allow requesting again in case running script is disabled by user later
			this.isRequestingEnablingRunningScript = false;
			return;
		}

		// close the editor if user declined, the latch is kept because the editor is being closed
		// [Workaround] delayed closing to prevent crashing on macOS
		this.IsEnabled = false;
		this.SynchronizationContext.PostDelayed(this.Close, 300);
	}


	/// <summary>
	/// Get or set log analysis script set to be edited.
	/// </summary>
	public LogAnalysisScriptSet? ScriptSetToEdit
	{
		get => this.scriptSetToEdit;
		set
		{
			this.VerifyAccess();
			if (this.IsOpened)
				throw new InvalidOperationException();
			this.scriptSetToEdit = value;
		}
	}
	
	
	// URI of document of setup script.
	public Uri? SetupScriptDocumentUri => this.GetValue(SetupScriptDocumentUriProperty);


	/// <summary>
	/// Show dialog to edit script set.
	/// </summary>
	/// <param name="parent">Parent window.</param>
	/// <param name="scriptSet">Script set to edit.</param>
	public static void Show(Avalonia.Controls.Window parent, LogAnalysisScriptSet? scriptSet)
	{
		if (scriptSet is not null && Dialogs.TryGetValue(scriptSet, out var dialog))
		{
			dialog.ActivateAndBringToFront();
			return;
		}
		dialog = new LogAnalysisScriptSetEditorDialog
		{
			scriptSetToEdit = scriptSet,
		};
		if (scriptSet is not null)
			Dialogs[scriptSet] = dialog;
		dialog.Show(parent);
	}
	
	
#if DEBUG
	/// <summary>
	/// Show dialog asynchronously to edit script set stored in file.
	/// </summary>
	/// <param name="parent">Parent window.</param>
	/// <param name="fileName">Name of file which stored the script set.</param>
	/// <returns>True if dialog has been shown as expected.</returns>
	public static async Task<bool> ShowAsync(Avalonia.Controls.Window parent, string fileName)
	{
		// load script set
		var scriptSet = await Global.RunOrDefaultAsync(async () => await LogAnalysisScriptSet.LoadAsync(App.Current, fileName));
		if (scriptSet is null)
		{
			_ = new MessageDialog
			{
				Icon = MessageDialogIcon.Error,
				Message = $"Unable to load script set from '{fileName}'.",
			}.ShowDialog(parent);
			return false;
		}
		
		// edit
		var dialog = new LogAnalysisScriptSetEditorDialog
		{
			fileNameToSave = fileName,
			scriptSetToEdit = scriptSet,
		};
		dialog.Show(parent);
		return true;
	}
#endif


	// Update URIs of document of script.
	void UpdateDocumentUris()
	{ }
}
