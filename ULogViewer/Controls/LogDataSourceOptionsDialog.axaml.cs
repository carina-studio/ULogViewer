using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CarinaStudio.AppSuite;
using CarinaStudio.AppSuite.Controls;
using CarinaStudio.AppSuite.Controls.Highlighting;
using CarinaStudio.Collections;
using CarinaStudio.Controls;
using CarinaStudio.IO;
using CarinaStudio.Threading;
using CarinaStudio.ULogViewer.Logs.DataSources;
using CarinaStudio.Windows.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using ListBox = Avalonia.Controls.ListBox;

namespace CarinaStudio.ULogViewer.Controls;

/// <summary>
/// Dialog to edit <see cref="LogDataSourceOptions"/>.
/// </summary>
class LogDataSourceOptionsDialog : AppSuite.Controls.InputDialog<IULogViewerApplication>
{
	/// <summary>
	/// Property of <see cref="DataSourceProvider"/>.
	/// </summary>
	public static readonly StyledProperty<ILogDataSourceProvider?> DataSourceProviderProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, ILogDataSourceProvider?>(nameof(DataSourceProvider));
	/// <summary>
	/// <see cref="IValueConverter"/> to convert from True to <see cref="DialogItemSize.Small"/>, <see cref="DialogItemSize.Default"/> otherwise.
	/// </summary>
	public static readonly IValueConverter TrueToSmallDialogItemSizeConverter = new FuncValueConverter<bool, DialogItemSize>(value => value ? DialogItemSize.Small : DialogItemSize.Default);


	// Static fields.
	static readonly StyledProperty<Uri?> CategoryReferenceUriProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, Uri?>(nameof(CategoryReferenceUri));
	static readonly StyledProperty<Uri?> CommandReferenceUriProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, Uri?>(nameof(CommandReferenceUri));
	static readonly DirectProperty<LogDataSourceOptionsDialog, SyntaxHighlightingDefinitionSet> CommandSyntaxHighlightingDefinitionSetProperty = AvaloniaProperty.RegisterDirect<LogDataSourceOptionsDialog, SyntaxHighlightingDefinitionSet>(nameof(CommandSyntaxHighlightingDefinitionSet), d => d.CommandSyntaxHighlightingDefinitionSet);
	static readonly StyledProperty<Uri?> ConnectionStringReferenceUriProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, Uri?>(nameof(ConnectionStringReferenceUri));
	static readonly StyledProperty<bool> IsAzureRelatedDataSourceProviderProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsAzureRelatedDataSourceProvider));
	static readonly StyledProperty<bool> IsCategoryRequiredProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsCategoryRequired));
	static readonly StyledProperty<bool> IsCategorySupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsCategorySupported));
	static readonly StyledProperty<bool> IsCommandSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsCommandSupported));
	static readonly StyledProperty<bool> IsConnectionStringRequiredProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsConnectionStringRequired));
	static readonly StyledProperty<bool> IsConnectionStringSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsConnectionStringSupported));
	static readonly StyledProperty<bool> IsEncodingSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsEncodingSupported));
	static readonly StyledProperty<bool> IsEnvironmentVariablesSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsEnvironmentVariablesSupported));
	static readonly StyledProperty<bool> IsFileNameSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsFileNameSupported));
	static readonly StyledProperty<bool> IsFormatJsonDataSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsFormatJsonDataSupported));
	static readonly StyledProperty<bool> IsFormatXmlDataSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsFormatXmlDataSupported));
	static readonly StyledProperty<bool> IsIncludeStandardErrorSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsIncludeStandardErrorSupported));
	static readonly StyledProperty<bool> IsIPEndPointSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsIPEndPointSupported));
	static readonly StyledProperty<bool> IsLineAcrossDatagramsAllowedSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsLineAcrossDatagramsAllowedSupported));
	static readonly StyledProperty<bool> IsPasswordRequiredProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsPasswordRequired));
	static readonly StyledProperty<bool> IsPasswordSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsPasswordSupported));
	static readonly StyledProperty<bool> IsProcessIdSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsProcessIdSupported));
	static readonly StyledProperty<bool> IsProcessNameSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsProcessNameSupported));
	static readonly StyledProperty<bool> IsQueryStringRequiredProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsQueryStringRequired));
	static readonly StyledProperty<bool> IsQueryStringSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsQueryStringSupported));
	static readonly StyledProperty<bool> IsResourceOnAzureSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsResourceOnAzureSupported));
	static readonly StyledProperty<bool> IsSelectingFileNameProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsSelectingFileName));
	static readonly StyledProperty<bool> IsSelectingWorkingDirectoryProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsSelectingWorkingDirectory));
	static readonly StyledProperty<bool> IsSetupCommandsSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsSetupCommandsSupported));
	static readonly StyledProperty<bool> IsTeardownCommandsSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsTeardownCommandsSupported));
	static readonly StyledProperty<bool> IsTemplateProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsTemplate));
	static readonly StyledProperty<bool> IsUriSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsUriSupported));
	static readonly StyledProperty<bool> IsUseTextShellSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsUseTextShellSupported));
	static readonly StyledProperty<bool> IsUserNameRequiredProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsUserNameRequired));
	static readonly StyledProperty<bool> IsUserNameSupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsUserNameSupported));
	static readonly StyledProperty<bool> IsWorkingDirectorySupportedProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, bool>(nameof(IsWorkingDirectorySupported));
	static readonly StyledProperty<Uri?> QueryStringReferenceUriProperty = AvaloniaProperty.Register<LogDataSourceOptionsDialog, Uri?>(nameof(QueryStringReferenceUri));
	static readonly DirectProperty<LogDataSourceOptionsDialog, SyntaxHighlightingDefinitionSet> SqlSyntaxHighlightingDefinitionSetProperty = AvaloniaProperty.RegisterDirect<LogDataSourceOptionsDialog, SyntaxHighlightingDefinitionSet>(nameof(SqlSyntaxHighlightingDefinitionSet), d => d.SqlSyntaxHighlightingDefinitionSet);


	// Fields.
	readonly ScrollViewer baseScrollViewer;
	readonly TextBox categoryTextBox;
	readonly TextBox commandTextBox;
	Range<int> commandTextBoxSelection;
	readonly TextBox connectionStringTextBox;
	readonly ComboBox encodingComboBox;
	readonly SortedObservableList<Tuple<string, string>> environmentVariables = new((lhs, rhs) => 
		string.Compare(lhs.Item1, rhs.Item1, StringComparison.Ordinal));
	readonly AppSuite.Controls.ListBox environmentVariablesListBox;
	readonly TextBox fileNameTextBox;
	readonly ToggleSwitch formatJsonDataSwitch;
	readonly ToggleSwitch formatXmlDataSwitch;
	readonly ToggleSwitch includeStderrSwitch;
	Control? initFocusedControl;
	readonly IPAddressTextBox ipAddressTextBox;
	readonly ToggleSwitch isLineAcrossDatagramsAllowedSwitch;
	readonly ToggleSwitch isResourceOnAzureSwitch;
	readonly TextBox passwordTextBox;
	readonly IntegerTextBox portTextBox;
	readonly IntegerTextBox processIdTextBox;
	readonly TextBox processNameTextBox;
	readonly TextBox queryStringTextBox;
	readonly ScheduledAction saveCommandTextBoxSelectionAction;
	readonly ObservableList<string> setupCommands = new();
	readonly AppSuite.Controls.ListBox setupCommandsListBox;
	readonly ObservableList<string> teardownCommands = new();
	readonly AppSuite.Controls.ListBox teardownCommandsListBox;
	readonly UriTextBox uriTextBox;
	readonly TextBox userNameTextBox;
	readonly ToggleSwitch useTextShellSwitch;
	readonly TextBox workingDirectoryTextBox;


	/// <summary>
	/// Initialize new <see cref="LogDataSourceOptionsDialog"/>.
	/// </summary>
	public LogDataSourceOptionsDialog()
	{
		this.EditEnvironmentVariableCommand = new Command<Tuple<string, string>>(this.EditEnvironmentVariable);
		this.EditSetupTeardownCommandCommand = new Command<ListBoxItem>(this.EditSetupTeardownCommand);
		this.RemoveEnvironmentVariableCommand = new Command<Tuple<string, string>>(this.RemoveEnvironmentVariable);
		this.RemoveSetupTeardownCommandCommand = new Command<ListBoxItem>(this.RemoveSetupTeardownCommand);
		this.UpdateSyntaxHighlightingDefinitionSets();
		AvaloniaXamlLoader.Load(this);
		this.baseScrollViewer = this.Get<ScrollViewer>(nameof(baseScrollViewer)).Also(it =>
		{
			var bottomShadow = this.Get<Border>("bottomShadow");
			it.SizeChanged += (_, e) =>
			{
				bottomShadow.IsVisible = e.NewSize.Height < it.Extent.Height;
			};
		});
		this.categoryTextBox = this.Get<TextBox>(nameof(categoryTextBox));
		this.commandTextBox = this.Get<TextBox>(nameof(commandTextBox)).Also(it =>
		{
			it.GotFocus += (_, _) =>
			{
				this.saveCommandTextBoxSelectionAction?.Cancel();
				it.SelectionStart = this.commandTextBoxSelection.Start.GetValueOrDefault();
				it.SelectionEnd = this.commandTextBoxSelection.End.GetValueOrDefault();
			};
			it.LostFocus += (_, _) =>
				this.saveCommandTextBoxSelectionAction?.Cancel();
			it.GetObservable(TextBox.SelectionEndProperty).Subscribe(_ =>
				this.saveCommandTextBoxSelectionAction?.Schedule());
			it.GetObservable(TextBox.SelectionStartProperty).Subscribe(_ =>
				this.saveCommandTextBoxSelectionAction?.Schedule());
		});
		this.connectionStringTextBox = this.Get<TextBox>(nameof(this.connectionStringTextBox));
		this.encodingComboBox = this.Get<ComboBox>(nameof(encodingComboBox));
		this.environmentVariablesListBox = this.Get<AppSuite.Controls.ListBox>(nameof(environmentVariablesListBox));
		this.fileNameTextBox = this.Get<TextBox>(nameof(fileNameTextBox));
		this.formatJsonDataSwitch = this.Get<ToggleSwitch>(nameof(formatJsonDataSwitch)).Also(it =>
		{
			it.IsCheckedChanged += this.OnFormatDataSwitchIsCheckedChanged;
		});
		this.formatXmlDataSwitch = this.Get<ToggleSwitch>(nameof(formatXmlDataSwitch)).Also(it =>
		{
			it.IsCheckedChanged += this.OnFormatDataSwitchIsCheckedChanged;
		});
		this.includeStderrSwitch = this.Get<ToggleSwitch>(nameof(includeStderrSwitch));
		this.ipAddressTextBox = this.Get<IPAddressTextBox>(nameof(ipAddressTextBox));
		this.isLineAcrossDatagramsAllowedSwitch = this.Get<ToggleSwitch>(nameof(isLineAcrossDatagramsAllowedSwitch));
		this.isResourceOnAzureSwitch = this.Get<ToggleSwitch>(nameof(isResourceOnAzureSwitch));
		this.passwordTextBox = this.Get<TextBox>(nameof(passwordTextBox));
		this.portTextBox = this.Get<IntegerTextBox>(nameof(portTextBox));
		this.processIdTextBox = this.Get<IntegerTextBox>(nameof(processIdTextBox));
		this.processNameTextBox = this.Get<TextBox>(nameof(processNameTextBox));
		this.queryStringTextBox = this.Get<TextBox>(nameof(queryStringTextBox));
		this.saveCommandTextBoxSelectionAction = new(() =>
		{
			if (this.commandTextBox.IsFocused)
				this.commandTextBoxSelection = new(this.commandTextBox.SelectionStart, this.commandTextBox.SelectionEnd);
		});
		this.setupCommandsListBox = this.Get<AppSuite.Controls.ListBox>(nameof(setupCommandsListBox)).Also(it =>
		{
			ListBoxItemDragging.SetItemDraggingEnabled(it, true);
			it.AddHandler(ListBoxItemDragging.ItemDragStartedEvent, (sender, e) =>
			{
				if (sender is ListBox listBox)
					OnSetupTeardownCommandsListBoxItemDragStarted(listBox, e);
			});
			it.AddHandler(ListBoxItemDragging.ItemDroppedEvent, (sender, e) =>
			{
				if (sender is ListBox listBox)
					this.OnSetupTeardownCommandsListBoxItemDropped(listBox, e);
			});
		});
		this.teardownCommandsListBox = this.Get<AppSuite.Controls.ListBox>(nameof(teardownCommandsListBox)).Also(it =>
		{
			ListBoxItemDragging.SetItemDraggingEnabled(it, true);
			it.AddHandler(ListBoxItemDragging.ItemDragStartedEvent, (sender, e) =>
			{
				if (sender is ListBox listBox)
					OnSetupTeardownCommandsListBoxItemDragStarted(listBox, e);
			});
			it.AddHandler(ListBoxItemDragging.ItemDroppedEvent, (sender, e) =>
			{
				if (sender is ListBox listBox)
					this.OnSetupTeardownCommandsListBoxItemDropped(listBox, e);
			});
		});
		this.uriTextBox = this.Get<UriTextBox>(nameof(uriTextBox));
		this.userNameTextBox = this.Get<TextBox>(nameof(userNameTextBox));
		this.useTextShellSwitch = this.Get<ToggleSwitch>(nameof(useTextShellSwitch));
		this.workingDirectoryTextBox = this.Get<TextBox>(nameof(workingDirectoryTextBox));
	}
	
	
	/// <summary>
	/// Add environment variable.
	/// </summary>
	public async Task AddEnvironmentVariable()
	{
		// create environment variable
		var envVar = default(Tuple<string, string>);
		while (true)
		{
			envVar = await new EnvVarEditorDialog
			{
				EnvironmentVariable = envVar
			}.ShowDialog<Tuple<string, string>?>(this);
			if (envVar is null)
				return;
			if (this.environmentVariables.FirstOrDefault(it => it.Item1 == envVar.Item1) is null)
				break;
			await new MessageDialog
			{
				Icon = MessageDialogIcon.Warning,
				Message = new FormattedString().Also(it =>
				{
					it.Arg1 = envVar.Item1;
					it.BindToResource(FormattedString.FormatProperty, this, "String/LogDataSourceOptions.EnvironmentVariables.Duplicated");
				})
			}.ShowDialog(this);
		}
		
		// add environment variable
		var index = this.environmentVariables.Add(envVar);
		this.SelectListBoxItem(this.environmentVariablesListBox, index);
	}


	/// <summary>
	/// Add setup command.
	/// </summary>
	public async Task AddSetupCommand()
	{
		var command = (await new TextShellCommandInputDialog().ShowDialog<string?>(this))?.Trim();
		if (!string.IsNullOrWhiteSpace(command))
		{
			this.setupCommands.Add(command);
			this.SelectListBoxItem(this.setupCommandsListBox, this.setupCommands.Count - 1);
		}
	}


	/// <summary>
	/// Add teardown command.
	/// </summary>
	public async Task AddTeardownCommand()
	{
		var command = (await new TextShellCommandInputDialog().ShowDialog<string?>(this))?.Trim();
		if (!string.IsNullOrWhiteSpace(command))
		{
			this.teardownCommands.Add(command);
			this.SelectListBoxItem(this.teardownCommandsListBox, this.teardownCommands.Count - 1);
		}
	}


	// URI of reference of category.
	internal Uri? CategoryReferenceUri => this.GetValue(CategoryReferenceUriProperty);


	// URI of reference of command.
	internal Uri? CommandReferenceUri => this.GetValue(CommandReferenceUriProperty);


	/// <summary>
	/// Syntax highlighting definition set for text-shell command.
	/// </summary>
	public SyntaxHighlightingDefinitionSet CommandSyntaxHighlightingDefinitionSet
	{
		get;
		private set => this.SetAndRaise(CommandSyntaxHighlightingDefinitionSetProperty, ref field, value);
	}


	// URI of reference of connection string.
	internal Uri? ConnectionStringReferenceUri => this.GetValue(ConnectionStringReferenceUriProperty);


	/// <summary>
	/// Get or set <see cref="ILogDataSourceProvider"/> which needs the <see cref="LogDataSourceOptions"/>.
	/// </summary>
	public ILogDataSourceProvider? DataSourceProvider
	{
		get => this.GetValue(DataSourceProviderProperty);
		set => this.SetValue(DataSourceProviderProperty, value);
	}


	/// <summary>
	/// All encodings.
	/// </summary>
	public IList<Encoding> Encodings { get; } = Encoding.GetEncodings().Let(it =>
	{
		var array = new Encoding[it.Length];
		for (var i = it.Length - 1; i >= 0; --i)
			array[i] = it[i].GetEncoding();
		return array;
	});


	/// <summary>
	/// Environment variables.
	/// </summary>
	public IList<Tuple<string, string>> EnvironmentVariables => this.environmentVariables;
	
	
	// Edit environment variable.
	async Task EditEnvironmentVariable(Tuple<string, string> envVar)
	{
		// edit environment variable
		Tuple<string, string>? newEnvVar = envVar;
		while (true)
		{
			newEnvVar = await new EnvVarEditorDialog
			{
				EnvironmentVariable = newEnvVar
			}.ShowDialog<Tuple<string, string>?>(this);
			if (newEnvVar is null || (newEnvVar.Item1 == envVar.Item1 && newEnvVar.Item2 == envVar.Item2))
				return;
			if (newEnvVar.Item1 == envVar.Item1 || this.environmentVariables.FirstOrDefault(it => it.Item1 == newEnvVar.Item1) is null)
				break;
			await new MessageDialog
			{
				Icon = MessageDialogIcon.Warning,
				Message = new FormattedString().Also(it =>
				{
					it.Arg1 = newEnvVar.Item1;
					it.BindToResource(FormattedString.FormatProperty, this, "String/LogDataSourceOptions.EnvironmentVariables.Duplicated");
				})
			}.ShowDialog(this);
		}
		
		// update environment variable
		this.environmentVariables.RemoveAll(it => it.Item1 == envVar.Item1);
		var index = this.environmentVariables.Add(newEnvVar);
		this.SelectListBoxItem(this.environmentVariablesListBox, index);
	}
	
	
	/// <summary>
	/// Command to edit environment variable.
	/// </summary>
	public ICommand EditEnvironmentVariableCommand { get; }


	// Edit given setup or teardown command.
	async Task EditSetupTeardownCommand(ListBoxItem item)
	{
		// find index of command
		var listBox = (ListBox)item.Parent.AsNonNull();
		var isSetupCommand = ReferenceEquals(listBox, this.setupCommandsListBox);
		var index = isSetupCommand ? this.setupCommands.IndexOf((string)item.DataContext.AsNonNull()) : this.teardownCommands.IndexOf((string)item.DataContext.AsNonNull());
		if (index < 0)
			return;

		// edit
		var newCommand = (await new TextShellCommandInputDialog
		{
			InitialCommand = item.DataContext as string,
		}.ShowDialog<string?>(this))?.Trim();
		if (string.IsNullOrEmpty(newCommand))
		{
			this.SelectListBoxItem(listBox, index);
			return;
		}

		// update command
		if (isSetupCommand)
			this.setupCommands[index] = newCommand;
		else
			this.teardownCommands[index] = newCommand;
		this.SelectListBoxItem(listBox, index);
	}


	/// <summary>
	/// Command to edit setup/teardown command.
	/// </summary>
	public ICommand EditSetupTeardownCommandCommand { get; }


	// Generate valid result.
	protected override Task<object?> GenerateResultAsync(CancellationToken cancellationToken)
	{
		// check category
		if (this.IsCategoryRequired && string.IsNullOrWhiteSpace(this.categoryTextBox.Text))
		{
			this.Get<Control>("categoryItem").Let(it =>
			{
				this.baseScrollViewer.ScrollIntoView(it, true);
				this.AnimateItem(it);
			});
			this.categoryTextBox.Focus();
			return Task.FromResult<object?>(null);
		}
		
		// check connection string
		if (this.GetValue(IsConnectionStringRequiredProperty) && string.IsNullOrWhiteSpace(this.connectionStringTextBox.Text))
		{
			this.Get<Control>("connectionStringContainer").Let(it =>
			{
				this.baseScrollViewer.ScrollIntoView(it, true);
				this.AnimateItem(it);
			});
			this.connectionStringTextBox.Focus();
			return Task.FromResult<object?>(null);
		}
		
		// check query string
		if (this.IsQueryStringRequired && string.IsNullOrWhiteSpace(this.queryStringTextBox.Text))
		{
			this.Get<Control>("queryStringContainer").Let(it =>
			{
				this.baseScrollViewer.ScrollIntoView(it, true);
				this.AnimateItem(it);
			});
			this.queryStringTextBox.Focus();
			return Task.FromResult<object?>(null);
		}
		
		// check username
		if (this.IsUserNameRequired && string.IsNullOrWhiteSpace(this.userNameTextBox.Text))
		{
			this.Get<Control>("userNameItem").Let(it =>
			{
				this.baseScrollViewer.ScrollIntoView(it, true);
				this.AnimateItem(it);
			});
			this.userNameTextBox.Focus();
			return Task.FromResult<object?>(null);
		}
		
		// check password
		if (this.IsPasswordRequired && string.IsNullOrWhiteSpace(this.passwordTextBox.Text))
		{
			this.Get<Control>("passwordItem").Let(it =>
			{
				this.baseScrollViewer.ScrollIntoView(it, true);
				this.AnimateItem(it);
			});
			this.passwordTextBox.Focus();
			return Task.FromResult<object?>(null);
		}
		
		// check IP address
		if (this.IsIPEndPointSupported && !this.ipAddressTextBox.IsTextValid)
		{
			this.Get<Control>("ipAddressItem").Let(it =>
			{
				this.baseScrollViewer.ScrollIntoView(it, true);
				this.AnimateItem(it);
			});
			this.ipAddressTextBox.Focus();
			return Task.FromResult<object?>(null);
		}
		
		// generate data source options
		var options = new LogDataSourceOptions();
		if (this.IsCategorySupported)
			options.Category = this.categoryTextBox.Text?.Trim();
		if (this.IsCommandSupported)
			options.Command = this.commandTextBox.Text?.Trim();
		if (this.GetValue(IsConnectionStringSupportedProperty))
			options.ConnectionString = this.connectionStringTextBox.Text?.Trim();
		if (this.IsEncodingSupported)
			options.Encoding = this.encodingComboBox.SelectedItem as Encoding;
		if (this.IsEnvironmentVariablesSupported)
		{
			options.EnvironmentVariables = new Dictionary<string, string>().Also(it =>
			{
				foreach (var envVar in this.environmentVariables)
					it[envVar.Item1] = envVar.Item2;
			});
		}
		if (this.IsFileNameSupported)
			options.FileName = this.fileNameTextBox.Text?.Trim();
		if (this.GetValue(IsFormatJsonDataSupportedProperty))
			options.FormatJsonData = this.formatJsonDataSwitch.IsChecked.GetValueOrDefault();
		if (this.GetValue(IsFormatXmlDataSupportedProperty))
			options.FormatXmlData = this.formatXmlDataSwitch.IsChecked.GetValueOrDefault();
		if (this.GetValue(IsIncludeStandardErrorSupportedProperty))
			options.IncludeStandardError = this.includeStderrSwitch.IsChecked.GetValueOrDefault();
		if (this.IsIPEndPointSupported)
		{
			this.ipAddressTextBox.Object?.Let(address =>
			{
				options.IPEndPoint = new IPEndPoint(address, (int)this.portTextBox.Value.GetValueOrDefault());
			});
		}
		if (this.IsLineAcrossDatagramsAllowedSupported)
			options.IsLineAcrossDatagramsAllowed = this.isLineAcrossDatagramsAllowedSwitch.IsChecked.GetValueOrDefault();
		if (this.IsQueryStringSupported)
			options.QueryString = this.queryStringTextBox.Text?.Trim();
		if (this.IsPasswordSupported)
			options.Password = this.passwordTextBox.Text?.Trim();
		if (this.IsProcessIdSupported)
			options.ProcessId = (int?)this.processIdTextBox.Value;
		if (this.IsProcessNameSupported)
			options.ProcessName = this.processNameTextBox.Text?.Trim();
		if (this.GetValue(IsResourceOnAzureSupportedProperty))
			options.IsResourceOnAzure = this.isResourceOnAzureSwitch.IsChecked.GetValueOrDefault();
		if (this.IsSetupCommandsSupported)
			options.SetupCommands = this.setupCommands;
		if (this.IsTeardownCommandsSupported)
			options.TeardownCommands = this.teardownCommands;
		if (this.IsUriSupported)
			options.Uri = this.uriTextBox.Object;
		if (this.IsUserNameSupported)
			options.UserName = this.userNameTextBox.Text?.Trim();
		if (this.GetValue(IsUseTextShellSupportedProperty))
			options.UseTextShell = this.useTextShellSwitch.IsChecked.GetValueOrDefault();
		if (this.IsWorkingDirectorySupported)
			options.WorkingDirectory = this.workingDirectoryTextBox.Text?.Trim();
		return Task.FromResult((object?)options);
	}


	// Whether the log data source provider is related to Azure or not.
	internal bool IsAzureRelatedDataSourceProvider => this.GetValue(IsAzureRelatedDataSourceProviderProperty);


	// Data source options states.
	internal bool IsCategoryRequired => this.GetValue(IsCategoryRequiredProperty);
	internal bool IsCategorySupported => this.GetValue(IsCategorySupportedProperty);
	internal bool IsCommandSupported => this.GetValue(IsCommandSupportedProperty);
	internal bool IsConnectionStringRequired => this.GetValue(IsConnectionStringRequiredProperty);
	internal bool IsConnectionStringSupported => this.GetValue(IsConnectionStringSupportedProperty);
	internal bool IsFileNameSupported => this.GetValue(IsFileNameSupportedProperty);
	internal bool IsEncodingSupported => this.GetValue(IsEncodingSupportedProperty);
	internal bool IsEnvironmentVariablesSupported => this.GetValue(IsEnvironmentVariablesSupportedProperty);
	internal bool IsFormatJsonDataSupported => this.GetValue(IsFormatJsonDataSupportedProperty);
	internal bool IsFormatXmlDataSupported => this.GetValue(IsFormatXmlDataSupportedProperty);
	internal bool IsIncludeStandardErrorSupported => this.GetValue(IsIncludeStandardErrorSupportedProperty);
	internal bool IsIPEndPointSupported => this.GetValue(IsIPEndPointSupportedProperty);
	internal bool IsLineAcrossDatagramsAllowedSupported => this.GetValue(IsLineAcrossDatagramsAllowedSupportedProperty);
	internal bool IsPasswordRequired => this.GetValue(IsPasswordRequiredProperty);
	internal bool IsPasswordSupported => this.GetValue(IsPasswordSupportedProperty);
	internal bool IsProcessIdSupported => this.GetValue(IsProcessIdSupportedProperty);
	internal bool IsProcessNameSupported => this.GetValue(IsProcessNameSupportedProperty);
	internal bool IsQueryStringRequired => this.GetValue(IsQueryStringRequiredProperty);
	internal bool IsQueryStringSupported => this.GetValue(IsQueryStringSupportedProperty);
	internal bool IsResourceOnAzureSupported => this.GetValue(IsResourceOnAzureSupportedProperty);
	internal bool IsSetupCommandsSupported => this.GetValue(IsSetupCommandsSupportedProperty);
	internal bool IsTeardownCommandsSupported => this.GetValue(IsTeardownCommandsSupportedProperty);
	internal bool IsUserNameRequired => this.GetValue(IsUserNameRequiredProperty);
	internal bool IsUserNameSupported => this.GetValue(IsUserNameSupportedProperty);
	internal bool IsUriSupported => this.GetValue(IsUriSupportedProperty);
	internal bool IsUseTextShellSupported => this.GetValue(IsUseTextShellSupportedProperty);
	internal bool IsWorkingDirectorySupported => this.GetValue(IsWorkingDirectorySupportedProperty);


	/// <summary>
	/// Check whether file name selection is on-going or not.
	/// </summary>
	public bool IsSelectingFileName => this.GetValue(IsSelectingFileNameProperty);


	/// <summary>
	/// Check whether working directory selection is on-going or not.
	/// </summary>
	public bool IsSelectingWorkingDirectory => this.GetValue(IsSelectingWorkingDirectoryProperty);


	/// <summary>
	/// Get or set whether the options is used for template or not.
	/// </summary>
	public bool IsTemplate
	{
		get =>this.GetValue(IsTemplateProperty);
		set => this.SetValue(IsTemplateProperty, value);
	}


	// Move given setup or teardown command down.
	void MoveSetupTeardownCommandDown(ListBoxItem item)
	{
		// find index of command
		var listBox = (Avalonia.Controls.ListBox)item.Parent.AsNonNull();
		var index = listBox == this.setupCommandsListBox ? this.setupCommands.IndexOf((string)item.DataContext.AsNonNull()) : this.teardownCommands.IndexOf((string)item.DataContext.AsNonNull());
		if (index < 0)
			return;

		// move command
		var commands = (item.Parent == this.setupCommandsListBox ? this.setupCommands : this.teardownCommands);
		if (index < commands.Count - 1)
		{
			commands.Move(index, index + 1);
			++index;
		}
		this.SelectListBoxItem(listBox, index);
	}
	
	
	// Called when check state of one of switch for formatting data changed.
	void OnFormatDataSwitchIsCheckedChanged(object? sender, RoutedEventArgs e)
	{
		if (sender is not ToggleSwitch toggleSwitch || !toggleSwitch.IsEnabled)
			return;
		if (!toggleSwitch.IsChecked.GetValueOrDefault())
		{
			this.formatJsonDataSwitch.IsEnabled = true;
			this.formatXmlDataSwitch.IsEnabled = true;
		}
		else if (ReferenceEquals(toggleSwitch, this.formatJsonDataSwitch))
		{
			this.formatXmlDataSwitch.IsEnabled = false;
			this.formatXmlDataSwitch.IsChecked = false;
		}
		else if (ReferenceEquals(toggleSwitch, this.formatXmlDataSwitch))
		{
			this.formatJsonDataSwitch.IsEnabled = false;
			this.formatJsonDataSwitch.IsChecked = false;
		}
	}


	// Called when double-tapped on list box.
	void OnListBoxDoubleClickOnItem(object? sender, ListBoxItemEventArgs e)
	{
		if (sender is not ListBox listBox)
			return;
		if (!listBox.TryFindListBoxItem(e.Item, out var listBoxItem) || listBoxItem == null)
			return;
		if (listBox == this.setupCommandsListBox || listBox == this.teardownCommandsListBox)
			_ = this.EditSetupTeardownCommand(listBoxItem);
		else if (listBox == this.environmentVariablesListBox)
			_ = this.EditEnvironmentVariable((Tuple<string, string>)listBoxItem.DataContext!);
	}


	// Called when list box lost focus.
	void OnListBoxLostFocus(object? sender, RoutedEventArgs e)
	{
		if (sender is not ListBox listBox)
			return;
		Dispatcher.UIThread.Post(() =>
		{
			if (!listBox.IsSelectedItemFocused)
				listBox.SelectedItems?.Clear();
		});
	}


	// Called when selection in list box changed.
	void OnListBoxSelectionChanged(object? sender, SelectionChangedEventArgs e)
	{
		if (sender is not ListBox listBox)
			return;
		if (listBox.SelectedIndex >= 0)
			listBox.ScrollIntoView(listBox.SelectedIndex);
	}


	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		// call base
		base.OnOpened(e);
		
		// move focus to first editor
		if (this.initFocusedControl is not null)
			this.SynchronizationContext.Post(() => this.initFocusedControl.Focus());
		else
			this.SynchronizationContext.Post(this.Close);
	}


	/// <inheritdoc/>
	protected override void OnOpening(EventArgs e)
	{
		// call base
		base.OnOpening(e);
		
		// remove last visible separator
		this.Get<Panel>("itemsPanel").Let(it =>
		{
			for (var i = it.Children.Count - 1; i >= 0; --i)
			{
				var child = it.Children[i];
				if (!child.IsVisible)
					continue;
				if (child is Separator)
					it.Children.RemoveAt(i);
				else if (child is Panel itemPanel)
				{
					child = itemPanel.Children[^1];
					if (child is Separator)
						itemPanel.Children.RemoveAt(itemPanel.Children.Count - 1);
				}
				break;
			}
		});
		
		// put options to control, must keep same order as controls in window
		var options = this.Options;
		if (this.IsCategorySupported)
		{
			this.categoryTextBox.Text = options.Category;
			this.initFocusedControl ??= this.categoryTextBox;
		}
		if (this.IsCommandSupported)
		{
			this.commandTextBox.Text = options.Command;
			this.initFocusedControl ??= this.commandTextBox;
		}
		if (this.IsEnvironmentVariablesSupported)
		{
			foreach (var (k, v) in options.EnvironmentVariables)
				this.environmentVariables.Add(new(k, v));
			this.initFocusedControl ??= this.environmentVariablesListBox;
		}
		if (this.IsFileNameSupported)
		{
			this.fileNameTextBox.Text = options.FileName;
			this.initFocusedControl ??= this.fileNameTextBox;
		}
		if (this.GetValue(IsFormatJsonDataSupportedProperty))
			this.formatJsonDataSwitch.IsChecked = options.FormatJsonData;
		if (this.GetValue(IsFormatXmlDataSupportedProperty)) 
			this.formatXmlDataSwitch.IsChecked = options.FormatXmlData;
		if (this.GetValue(IsIncludeStandardErrorSupportedProperty))
			this.includeStderrSwitch.IsChecked = options.IncludeStandardError;
		if (this.IsWorkingDirectorySupported)
		{
			this.workingDirectoryTextBox.Text = options.WorkingDirectory;
			this.initFocusedControl ??= this.workingDirectoryTextBox;
		}
		if (this.IsIPEndPointSupported)
		{
			options.IPEndPoint?.Let(it =>
			{
				this.ipAddressTextBox.Object = it.Address;
				this.portTextBox.Value = it.Port;
			});
			this.initFocusedControl ??= this.ipAddressTextBox;
		}
		if (this.IsLineAcrossDatagramsAllowedSupported)
			this.isLineAcrossDatagramsAllowedSwitch.IsChecked = options.IsLineAcrossDatagramsAllowed;
		if (this.GetValue(IsResourceOnAzureSupportedProperty))
			this.isResourceOnAzureSwitch.IsChecked = options.IsResourceOnAzure;
		if (this.IsUriSupported)
		{
			this.uriTextBox.Object = options.Uri;
			this.initFocusedControl ??= this.uriTextBox;
		}
		if (this.IsProcessIdSupported)
		{
			this.processIdTextBox.Value = options.ProcessId;
			this.initFocusedControl ??= this.processIdTextBox;
		}
		if (this.IsProcessNameSupported)
		{
			this.processNameTextBox.Text = options.ProcessName?.Trim();
			this.initFocusedControl ??= this.processNameTextBox;
		}
		if (this.IsEncodingSupported)
		{
			this.encodingComboBox.SelectedItem = options.Encoding ?? Encoding.UTF8;
			this.initFocusedControl ??= this.encodingComboBox;
		}
		if (this.GetValue(IsConnectionStringSupportedProperty))
		{
			this.connectionStringTextBox.Text = options.ConnectionString;
			this.initFocusedControl ??= this.connectionStringTextBox;
		}
		if (this.IsQueryStringSupported)
		{
			this.queryStringTextBox.Text = options.QueryString;
			this.initFocusedControl ??= this.queryStringTextBox;
		}
		if (this.IsUserNameSupported)
		{
			this.userNameTextBox.Text = options.UserName;
			this.initFocusedControl ??= this.userNameTextBox;
		}
		if (this.IsPasswordSupported)
		{
			this.passwordTextBox.Text = options.Password;
			this.initFocusedControl ??= this.passwordTextBox;
		}
		if (this.IsSetupCommandsSupported)
		{
			this.setupCommands.AddRange(options.SetupCommands);
			this.initFocusedControl ??= this.setupCommandsListBox;
		}
		if (this.GetValue(IsUseTextShellSupportedProperty))
		{
			this.useTextShellSwitch.IsChecked = options.UseTextShell;
			this.initFocusedControl ??= this.useTextShellSwitch;
		}
		if (this.IsTeardownCommandsSupported)
		{
			this.teardownCommands.AddRange(options.TeardownCommands);
			this.initFocusedControl ??= this.teardownCommandsListBox;
		}
	}


	// Called when property changed.
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		// call base
		base.OnPropertyChanged(change);

		// apply theme, synchronization context is not ready yet if theme is changed by constructor of base class
		if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
			this.SynchronizationContext?.Post(this.UpdateSyntaxHighlightingDefinitionSets);
		else if (change.Property == DataSourceProviderProperty
			|| change.Property == IsTemplateProperty)
		{
			this.RefreshOptionStates();
		}
	}


	// Called when user start dragging setup/teardown command.
	void OnSetupTeardownCommandsListBoxItemDragStarted(ListBox listBox, ListBoxItemDragEventArgs e)
	{
		if (listBox.ItemCount <= 1)
			e.Handled = true;
	}
	
	
	// Called when user dropped a setup/teardown command.
	void OnSetupTeardownCommandsListBoxItemDropped(ListBox listBox, ListBoxItemDragEventArgs e)
	{
		ObservableList<string> commands;
		if (ReferenceEquals(listBox, this.setupCommandsListBox))
			commands = this.setupCommands;
		else if (ReferenceEquals(listBox, this.teardownCommandsListBox))
			commands = this.teardownCommands;
		else
			return;
		var startIndex = e.StartItemIndex;
		var index = e.ItemIndex;
		if (startIndex >= 0 && startIndex < commands.Count && index >= 0 && index < commands.Count && startIndex != index)
		{
			commands.Move(startIndex, index);
			this.SelectListBoxItem(listBox, index);
		}
	}


	/// <summary>
	/// Get or set <see cref="LogDataSourceOptions"/> to be edited.
	/// </summary>
	public LogDataSourceOptions Options { get; init; }


	// URI of reference of query string.
	internal Uri? QueryStringReferenceUri => this.GetValue(QueryStringReferenceUriProperty);


	// Refresh state of all options.
	void RefreshOptionStates()
	{
		var provider = this.GetValue(DataSourceProviderProperty);
		if (provider != null)
		{
			var isTemplate = this.GetValue(IsTemplateProperty);
			this.SetValue(CategoryReferenceUriProperty, provider.GetSourceOptionReferenceUri(nameof(LogDataSourceOptions.Category)));
			this.SetValue(CommandReferenceUriProperty, provider.GetSourceOptionReferenceUri(nameof(LogDataSourceOptions.Command)));
			this.SetValue(ConnectionStringReferenceUriProperty, provider.GetSourceOptionReferenceUri(nameof(LogDataSourceOptions.ConnectionString)));
			this.SetValue(IsAzureRelatedDataSourceProviderProperty, provider is AzureCliLogDataSourceProvider);
			this.SetValue(IsCategoryRequiredProperty, !isTemplate && provider.IsSourceOptionRequired(nameof(LogDataSourceOptions.Category)));
			this.SetValue(IsCategorySupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.Category)));
			this.SetValue(IsCommandSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.Command)));
			this.SetValue(IsConnectionStringRequiredProperty, !isTemplate && provider.IsSourceOptionRequired(nameof(LogDataSourceOptions.ConnectionString)));
			this.SetValue(IsConnectionStringSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.ConnectionString)));
			this.SetValue(IsEncodingSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.Encoding)));
			this.SetValue(IsEnvironmentVariablesSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.EnvironmentVariables)));
			this.SetValue(IsFileNameSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.FileName)));
			this.SetValue(IsFormatJsonDataSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.FormatJsonData)));
			this.SetValue(IsFormatXmlDataSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.FormatXmlData)));
			this.SetValue(IsIncludeStandardErrorSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.IncludeStandardError)));
			this.SetValue(IsIPEndPointSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.IPEndPoint)));
			this.SetValue(IsLineAcrossDatagramsAllowedSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.IsLineAcrossDatagramsAllowed)));
			this.SetValue(IsPasswordRequiredProperty, !isTemplate && provider.IsSourceOptionRequired(nameof(LogDataSourceOptions.Password)));
			this.SetValue(IsPasswordSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.Password)));
			this.SetValue(IsProcessIdSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.ProcessId)));
			this.SetValue(IsProcessNameSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.ProcessName)));
			this.SetValue(IsQueryStringRequiredProperty, !isTemplate && provider.IsSourceOptionRequired(nameof(LogDataSourceOptions.QueryString)));
			this.SetValue(IsQueryStringSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.QueryString)));
			this.SetValue(IsResourceOnAzureSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.IsResourceOnAzure)));
			this.SetValue(IsSetupCommandsSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.SetupCommands)));
			this.SetValue(IsTeardownCommandsSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.TeardownCommands)));
			this.SetValue(IsUriSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.Uri)));
			this.SetValue(IsUserNameRequiredProperty, !isTemplate && provider.IsSourceOptionRequired(nameof(LogDataSourceOptions.UserName)));
			this.SetValue(IsUserNameSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.UserName)));
			this.SetValue(IsUseTextShellSupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.UseTextShell)));
			this.SetValue(IsWorkingDirectorySupportedProperty, provider.IsSourceOptionSupported(nameof(LogDataSourceOptions.WorkingDirectory)));
			this.SetValue(QueryStringReferenceUriProperty, provider.GetSourceOptionReferenceUri(nameof(LogDataSourceOptions.QueryString)));
		}
		else
		{
			this.SetValue(CategoryReferenceUriProperty, null);
			this.SetValue(CommandReferenceUriProperty, null);
			this.SetValue(ConnectionStringReferenceUriProperty, null);
			this.SetValue(IsAzureRelatedDataSourceProviderProperty, false);
			this.SetValue(IsCategoryRequiredProperty, false);
			this.SetValue(IsCategorySupportedProperty, false);
			this.SetValue(IsCommandSupportedProperty, false);
			this.SetValue(IsConnectionStringRequiredProperty, false);
			this.SetValue(IsConnectionStringSupportedProperty, false);
			this.SetValue(IsEncodingSupportedProperty, false);
			this.SetValue(IsEnvironmentVariablesSupportedProperty, false);
			this.SetValue(IsFileNameSupportedProperty, false);
			this.SetValue(IsFormatJsonDataSupportedProperty, false);
			this.SetValue(IsFormatXmlDataSupportedProperty, false);
			this.SetValue(IsIncludeStandardErrorSupportedProperty, false);
			this.SetValue(IsIPEndPointSupportedProperty, false);
			this.SetValue(IsLineAcrossDatagramsAllowedSupportedProperty, false);
			this.SetValue(IsPasswordRequiredProperty, false);
			this.SetValue(IsPasswordSupportedProperty, false);
			this.SetValue(IsProcessIdSupportedProperty, false);
			this.SetValue(IsProcessNameSupportedProperty, false);
			this.SetValue(IsQueryStringRequiredProperty, false);
			this.SetValue(IsQueryStringSupportedProperty, false);
			this.SetValue(IsResourceOnAzureSupportedProperty, false);
			this.SetValue(IsSetupCommandsSupportedProperty, false);
			this.SetValue(IsTeardownCommandsSupportedProperty, false);
			this.SetValue(IsUriSupportedProperty, false);
			this.SetValue(IsUserNameRequiredProperty, false);
			this.SetValue(IsUserNameRequiredProperty, false);
			this.SetValue(IsUseTextShellSupportedProperty, false);
			this.SetValue(IsWorkingDirectorySupportedProperty, false);
			this.SetValue(QueryStringReferenceUriProperty, null);
		}
	}
	
	
	// Remove environment variable.
	void RemoveEnvironmentVariable(Tuple<string, string> envVar)
	{
		for (var i = this.environmentVariables.Count - 1; i >= 0; --i)
		{
			if (this.environmentVariables[i].Item1 == envVar.Item1)
			{
				this.environmentVariables.RemoveAt(i);
				this.SelectListBoxItem(this.environmentVariablesListBox, -1);
				break;
			}
		}
	}
	
	
	/// <summary>
	/// Command to remove environment variable.
	/// </summary>
	public ICommand RemoveEnvironmentVariableCommand { get; }


	// Remove given setup or teardown command.
	void RemoveSetupTeardownCommand(ListBoxItem item)
	{
		// find index of command
		var listBox = (ListBox)item.Parent.AsNonNull();
		var index = listBox == this.setupCommandsListBox ? this.setupCommands.IndexOf((string)item.DataContext.AsNonNull()) : this.teardownCommands.IndexOf((string)item.DataContext.AsNonNull());
		if (index < 0)
			return;

		// remove command
		if (listBox == this.setupCommandsListBox)
			this.setupCommands.RemoveAt(index);
		else
			this.teardownCommands.RemoveAt(index);
		this.SelectListBoxItem(listBox, -1);
	}


	/// <summary>
	/// Command to remove given setup or teardown command.
	/// </summary>
	public ICommand RemoveSetupTeardownCommandCommand { get; }


	/// <summary>
	/// Select file name.
	/// </summary>
	public async Task SelectFileName()
	{
		if (this.IsSelectingFileName)
			return;
		this.SetValue(IsSelectingFileNameProperty, true);
		var options = await new FilePickerOpenOptions().AlsoAsync(async options =>
		{
			await (Path.GetDirectoryName(this.fileNameTextBox.Text?.Trim())?.LetAsync(async path =>
			{
				if (path.IsValidFilePath() && await CarinaStudio.IO.Directory.ExistsAsync(path))
					options.SuggestedStartLocation = await this.StorageProvider.TryGetFolderFromPathAsync(path);
			}) ?? Task.CompletedTask);
		});
		var fileName = (await this.StorageProvider.OpenFilePickerAsync(options)).Let(it => 
			it.Count == 1 ? it[0].TryGetLocalPath() : null);
		if (!string.IsNullOrEmpty(fileName))
			this.fileNameTextBox.Text = fileName;
		this.SetValue(IsSelectingFileNameProperty, false);
	}


	// Select given item in list box.
	void SelectListBoxItem(ListBox listBox, int index)
	{
		this.SynchronizationContext.Post(() =>
		{
			listBox.SelectedItems?.Clear();
			if (index < 0 || index >= listBox.ItemCount)
				return;
			listBox.SelectedIndex = index;
			listBox.ScrollIntoView(index);
			listBox.FocusSelectedItem();
		});
	}


	/// <summary>
	/// Select working directory.
	/// </summary>
	public async Task SelectWorkingDirectory()
	{
		if (this.IsSelectingWorkingDirectory)
			return;
		this.SetValue(IsSelectingWorkingDirectoryProperty, true);
		var dirPath = await FileSystemItemSelection.SelectWorkingDirectory(this, this.workingDirectoryTextBox.Text?.Trim());
		if (!string.IsNullOrEmpty(dirPath))
			this.workingDirectoryTextBox.Text = dirPath;
		this.SetValue(IsSelectingWorkingDirectoryProperty, false);
	}


	/// <summary>x
	/// Setup commands.
	/// </summary>
	public IList<string> SetupCommands => this.setupCommands;


	/// <summary>
	/// Show options dialog of default text shell.
	/// </summary>
	public void ShowDefaultTextShellOptions() =>
		this.Application.ShowApplicationOptionsDialogAsync(AppOptionsDialog.DefaultTextShellSection);
	

	/// <summary>
	/// Syntax highlighting definition set for SQL.
	/// </summary>
	public SyntaxHighlightingDefinitionSet SqlSyntaxHighlightingDefinitionSet
	{
		get;
		private set => this.SetAndRaise(SqlSyntaxHighlightingDefinitionSetProperty, ref field, value);
	}


	/// <summary>
	/// Teardown commands.
	/// </summary>
	public IList<string> TeardownCommands => this.teardownCommands;


	// Update syntax highlighting definition sets to match the theme.
	[MemberNotNull(nameof(CommandSyntaxHighlightingDefinitionSet), nameof(SqlSyntaxHighlightingDefinitionSet))]
	void UpdateSyntaxHighlightingDefinitionSets()
	{
		this.CommandSyntaxHighlightingDefinitionSet = Highlighting.TextShellCommandSyntaxHighlighting.CreateDefinitionSet(this.Application);
		this.SqlSyntaxHighlightingDefinitionSet = Highlighting.SqlSyntaxHighlighting.CreateDefinitionSet(this.Application);
	}
}