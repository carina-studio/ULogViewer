using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using CarinaStudio.AppSuite.Controls;
using CarinaStudio.AppSuite.Controls.Highlighting;
using CarinaStudio.Threading;
using CarinaStudio.Windows.Input;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace CarinaStudio.ULogViewer.Controls;

/// <summary>
/// Dialog to let user input command of text-shell.
/// </summary>
class TextShellCommandInputDialog : InputDialog
{
    // Static fields.
    static readonly DirectProperty<TextShellCommandInputDialog, SyntaxHighlightingDefinitionSet> SyntaxHighlightingDefinitionSetProperty = AvaloniaProperty.RegisterDirect<TextShellCommandInputDialog, SyntaxHighlightingDefinitionSet>(nameof(SyntaxHighlightingDefinitionSet), d => d.SyntaxHighlightingDefinitionSet);


    // Fields.
    readonly TextBox commandTextBox;


    // Constructor.
    public TextShellCommandInputDialog()
    {
        this.UpdateSyntaxHighlightingDefinitionSets();
        AvaloniaXamlLoader.Load(this);
        this.commandTextBox = this.Get<TextBox>(nameof(commandTextBox)).Also(it =>
        {
            it.GetObservable(TextBox.TextProperty).Subscribe(_ => this.InvalidateInput());
        });
    }


    // Generate result.
    protected override Task<object?> GenerateResultAsync(CancellationToken cancellationToken) =>
        Task.FromResult((object?)this.commandTextBox.Text);


    // Initial command.
    public string? InitialCommand { get; set; }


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
        this.SynchronizationContext.Post(() => this.commandTextBox.Focus());
    }


    /// <inheritdoc/>
    protected override void OnOpening(EventArgs e)
    {
        base.OnOpening(e);
        this.commandTextBox.Text = this.InitialCommand;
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


    // Validate input.
    protected override bool OnValidateInput() =>
        base.OnValidateInput() 
        && !string.IsNullOrWhiteSpace(this.commandTextBox.Text);
    

    /// <summary>
    /// Syntax highlighting definition set for text-shell command.
    /// </summary>
    public SyntaxHighlightingDefinitionSet SyntaxHighlightingDefinitionSet
    {
        get;
        private set => this.SetAndRaise(SyntaxHighlightingDefinitionSetProperty, ref field, value);
    }


    // Update syntax highlighting definition sets to match the theme.
    [MemberNotNull(nameof(SyntaxHighlightingDefinitionSet))]
    void UpdateSyntaxHighlightingDefinitionSets()
    {
        this.SyntaxHighlightingDefinitionSet = Highlighting.TextShellCommandSyntaxHighlighting.CreateDefinitionSet(this.Application);
    }
}
