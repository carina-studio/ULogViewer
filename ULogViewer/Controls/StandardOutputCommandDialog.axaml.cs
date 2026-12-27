using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using CarinaStudio.AppSuite;
using CarinaStudio.AppSuite.Controls.Highlighting;
using CarinaStudio.Threading;
using CarinaStudio.ULogViewer.Logs.DataSources;
using CarinaStudio.Windows.Input;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using System.Threading;

namespace CarinaStudio.ULogViewer.Controls;

/// <summary>
/// Dialog to edit command for standard output.
/// </summary>
class StandardOutputCommandDialog : AppSuite.Controls.InputDialog<IULogViewerApplication>
{
	// Static fields.
	static readonly DirectProperty<StandardOutputCommandDialog, SyntaxHighlightingDefinitionSet> CommandSyntaxHighlightingDefinitionSetProperty = AvaloniaProperty.RegisterDirect<StandardOutputCommandDialog, SyntaxHighlightingDefinitionSet>(nameof(CommandSyntaxHighlightingDefinitionSet), d => d.CommandSyntaxHighlightingDefinitionSet);
	static readonly AvaloniaProperty<bool?> UseTextShellProperty = AvaloniaProperty.Register<StandardOutputCommandDialog, bool?>(nameof(UseTextShell), null);


	// Fields.
	readonly TextBox commandTextBox;
	readonly ToggleSwitch useTextShellSwitch;


	/// <summary>
	/// Initialize new <see cref="StandardOutputCommandDialog"/> instance.
	/// </summary>
	public StandardOutputCommandDialog()
	{
		this.UpdateSyntaxHighlightingDefinitionSets();
		AvaloniaXamlLoader.Load(this);
		this.commandTextBox = this.Get<TextBox>(nameof(commandTextBox)).Also(it =>
		{
			it.GetObservable(TextBox.TextProperty).Subscribe(_ => this.InvalidateInput());
		});
		this.useTextShellSwitch = this.Get<ToggleSwitch>(nameof(useTextShellSwitch));
	}
	
	
	/// <summary>
	/// Get or set command.
	/// </summary>
	public string? Command { get; set; }


	/// <summary>
	/// Syntax highlighting definition set for command.
	/// </summary>
	public SyntaxHighlightingDefinitionSet CommandSyntaxHighlightingDefinitionSet
	{
		get;
		private set => this.SetAndRaise(CommandSyntaxHighlightingDefinitionSetProperty, ref field, value);
	}


	// Generate result.
	protected override Task<object?> GenerateResultAsync(CancellationToken cancellationToken)
	{
		this.Command = this.commandTextBox.Text?.Trim();
		if (this.GetValue<bool?>(UseTextShellProperty).HasValue)
			this.SetValue(UseTextShellProperty, this.useTextShellSwitch.IsChecked.GetValueOrDefault());
		return Task.FromResult<object?>(this.Command);
	}


	/// <inheritdoc/>
	protected override void OnEnterKeyClickedOnInputControl(Control control)
	{
		base.OnEnterKeyClickedOnInputControl(control);
		if (control == this.commandTextBox)
			this.GenerateResultCommand.TryExecute();
	}


	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		this.SynchronizationContext.Post(() =>
		{
			this.commandTextBox.Focus();
			this.commandTextBox.SelectAll();
		});
	}


	/// <inheritdoc/>
	protected override void OnOpening(EventArgs e)
	{
		base.OnOpening(e);
		this.commandTextBox.Text = this.Command;
		this.GetValue<bool?>(UseTextShellProperty)?.Let(it => this.useTextShellSwitch.IsChecked = it);
	}


	/// <inheritdoc/>
	protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
	{
		// call base
		base.OnPropertyChanged(change);

		// apply theme, synchronization context is not ready yet if theme is changed by constructor of base class
		if (change.Property == ThemeVariantScope.ActualThemeVariantProperty)
			this.SynchronizationContext?.Post(this.UpdateSyntaxHighlightingDefinitionSets);
	}


	/// <inheritdoc/>
	protected override bool OnValidateInput()
	{
		if (!base.OnValidateInput())
			return false;
		var command = this.commandTextBox.Text;
		if (string.IsNullOrWhiteSpace(command))
			return true;
		return !(new LogDataSourceOptions { Command = command }.CheckPlaceholderInCommands());
	}


	/// <summary>
	/// Show options dialog of default text shell.
	/// </summary>
	public void ShowDefaultTextShellOptions() =>
		this.Application.ShowApplicationOptionsDialogAsync(AppOptionsDialog.DefaultTextShellSection);


	// Update syntax highlighting definition sets to match the theme.
	[MemberNotNull(nameof(CommandSyntaxHighlightingDefinitionSet))]
	void UpdateSyntaxHighlightingDefinitionSets()
	{
		this.CommandSyntaxHighlightingDefinitionSet = Highlighting.TextShellCommandSyntaxHighlighting.CreateDefinitionSet(this.Application);
	}


	/// <summary>
	/// Get or set whether text-shell should be used or not.
	/// </summary>
	public bool? UseTextShell
	{
		get => this.GetValue<bool?>(UseTextShellProperty);
		set => this.SetValue(UseTextShellProperty, value);
	}
}
