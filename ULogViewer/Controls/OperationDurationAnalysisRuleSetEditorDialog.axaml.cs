using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using CarinaStudio.AppSuite.Controls;
using CarinaStudio.AppSuite.Controls.Highlighting;
using CarinaStudio.Collections;
using CarinaStudio.Configuration;
using CarinaStudio.Controls;
using CarinaStudio.Threading;
using CarinaStudio.ULogViewer.Logs.Profiles;
using CarinaStudio.ULogViewer.ViewModels.Analysis.ContextualBased;
using CarinaStudio.Windows.Input;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace CarinaStudio.ULogViewer.Controls;

/// <summary>
/// Dialog to edit <see cref="OperationDurationAnalysisRuleSet"/>.
/// </summary>
class OperationDurationAnalysisRuleSetEditorDialog : AppSuite.Controls.Dialog<IULogViewerApplication>
{
	// Static fields.
	static readonly Dictionary<OperationDurationAnalysisRuleSet, OperationDurationAnalysisRuleSetEditorDialog> DialogWithEditingRuleSets = new();
	static readonly SettingKey<bool> DonotShowRestrictionsWithNonProVersionKey = new("OperationDurationAnalysisRuleSetEditorDialog.DonotShowRestrictionsWithNonProVersion");
	static readonly DirectProperty<OperationDurationAnalysisRuleSetEditorDialog, SyntaxHighlightingDefinitionSet> PatternDefinitionSetProperty = AvaloniaProperty.RegisterDirect<OperationDurationAnalysisRuleSetEditorDialog, SyntaxHighlightingDefinitionSet>(nameof(PatternDefinitionSet), d => d.PatternDefinitionSet);

	
	// Fields.
	readonly LogProfileIconColorComboBox iconColorComboBox;
	readonly LogProfileIconComboBox iconComboBox;
	readonly TextBox nameTextBox;
	readonly ObservableList<OperationDurationAnalysisRuleSet.Rule> rules = new();
	readonly Avalonia.Controls.ListBox ruleListBox;
	OperationDurationAnalysisRuleSet? ruleSet;


	/// <summary>
	/// Initialize new <see cref="OperationDurationAnalysisRuleSetEditorDialog"/> instance.
	/// </summary>
	public OperationDurationAnalysisRuleSetEditorDialog()
	{
		this.UpdateSyntaxHighlightingDefinitionSets();
		this.AddRuleAfterCommand = new Command<OperationDurationAnalysisRuleSet.Rule>(this.AddRuleAfter);
		this.AddRuleBeforeCommand = new Command<OperationDurationAnalysisRuleSet.Rule>(this.AddRuleBefore);
		this.CopyRuleCommand = new Command<OperationDurationAnalysisRuleSet.Rule>(this.CopyRule);
		this.EditRuleCommand = new Command<OperationDurationAnalysisRuleSet.Rule>(this.EditRule);
		this.RemoveRuleCommand = new Command<OperationDurationAnalysisRuleSet.Rule>(this.RemoveRule);
		AvaloniaXamlLoader.Load(this);
		this.iconColorComboBox = this.Get<LogProfileIconColorComboBox>(nameof(iconColorComboBox));
		this.iconComboBox = this.Get<LogProfileIconComboBox>(nameof(iconComboBox));
		this.nameTextBox = this.Get<TextBox>(nameof(nameTextBox));
		this.ruleListBox = this.Get<AppSuite.Controls.ListBox>(nameof(ruleListBox)).Also(it =>
		{
			it.DoubleClickOnItem += (sender, e) => _ = this.EditRule((OperationDurationAnalysisRuleSet.Rule)e.Item);
			it.LostFocus += (_, _) => Dispatcher.UIThread.Post(() =>
			{
				if (!it.IsSelectedItemFocused)
					it.SelectedIndex = -1;
			});
			it.SelectionChanged += (_, _) =>
			{
				this.SynchronizationContext.Post(() =>
				{
					var index = it.SelectedIndex;
					if (index >= 0)
						it.ScrollIntoView(index);
				});
			};
		});
		this.AddHandler(KeyUpEvent, (sender, e) =>
		{
			if (this.ruleListBox.IsSelectedItemFocused && e.Key == Key.Enter)
				_ = this.EditRule((OperationDurationAnalysisRuleSet.Rule)this.ruleListBox.SelectedItem!);
		}, RoutingStrategies.Tunnel);
	}


	/// <summary>
	/// Add rule.
	/// </summary>
	public async Task AddRule()
	{
		if (await new OperationDurationAnalysisRuleEditorDialog().ShowDialog<OperationDurationAnalysisRuleSet.Rule?>(this) is not { } rule)
			return;
		this.rules.Add(rule);
		this.ruleListBox.SelectedItem = rule;
		this.ruleListBox.FocusSelectedItem();
	}


	// Add new rule after given rule.
	async Task AddRuleAfter(OperationDurationAnalysisRuleSet.Rule rule)
	{
		// edit rule
		var newRule = await new OperationDurationAnalysisRuleEditorDialog
		{
			DefaultBeginningConditions = rule.EndingConditions,
			DefaultBeginningPattern = rule.EndingPattern,
			DefaultBeginningPostActions = rule.EndingPostActions,
			DefaultBeginningPreActions = rule.EndingPreActions,
			DefaultResultType = rule.ResultType,
		}.ShowDialog<OperationDurationAnalysisRuleSet.Rule?>(this);

		// insert rule
		if (newRule is null)
			return;
		var index = this.rules.IndexOf(rule);
		if (index >= 0)
			this.rules.Insert(index + 1, newRule);
		else
			this.rules.Add(newRule);
		this.ruleListBox.SelectedItem = newRule;
		this.ruleListBox.FocusSelectedItem();
	}


	/// <summary>
	/// Command to add new rule after given rule.
	/// </summary>
	public ICommand AddRuleAfterCommand { get; }


	// Add new rule before given rule.
	async Task AddRuleBefore(OperationDurationAnalysisRuleSet.Rule rule)
	{
		// edit rule
		var newRule = await new OperationDurationAnalysisRuleEditorDialog
		{
			DefaultEndingConditions = rule.BeginningConditions,
			DefaultEndingPattern = rule.BeginningPattern,
			DefaultEndingPostActions = rule.BeginningPostActions,
			DefaultEndingPreActions = rule.BeginningPreActions,
			DefaultResultType = rule.ResultType,
		}.ShowDialog<OperationDurationAnalysisRuleSet.Rule?>(this);

		// insert rule
		if (newRule is null)
			return;
		var index = this.rules.IndexOf(rule);
		if (index >= 0)
			this.rules.Insert(index, newRule);
		else
			this.rules.Add(newRule);
		this.ruleListBox.SelectedItem = newRule;
		this.ruleListBox.FocusSelectedItem();
	}


	/// <summary>
	/// Command to add new rule before given rule.
	/// </summary>
	public ICommand AddRuleBeforeCommand { get; }


	/// <summary>
	/// Class all dialogs which are editing the given rule set.
	/// </summary>
	/// <param name="ruleSet">Rule set.</param>
	public static void CloseAll(OperationDurationAnalysisRuleSet ruleSet)
	{
		if (DialogWithEditingRuleSets.TryGetValue(ruleSet, out var dialog))
			dialog.Close();
	}


	/// <summary>
	/// Complete editing.
	/// </summary>
	public async Task CompleteEditing()
	{
		// validate parameters
		if (string.IsNullOrWhiteSpace(this.nameTextBox.Text))
		{
			this.HintForInput(this.Get<ScrollViewer>("contentScrollViewer"), this.Get<Control>("nameItem"), this.nameTextBox);
			return;
		}
		if (this.rules.IsEmpty())
		{
			this.HintForInput(this.Get<ScrollViewer>("contentScrollViewer"), this.Get<Control>("rulesItem"), this.Get<Control>("addRuleButton"));
			return;
		}
		
		// create rule set
		var ruleSet = this.ruleSet ?? new OperationDurationAnalysisRuleSet(this.Application, "");
		ruleSet.Icon = this.iconComboBox.SelectedItem.GetValueOrDefault();
		ruleSet.IconColor = this.iconColorComboBox.SelectedItem.GetValueOrDefault();
		ruleSet.Name = this.nameTextBox.Text.AsNonNull();
		ruleSet.Rules = this.rules;

		// add rule set
		if (!OperationDurationAnalysisRuleSetManager.Default.RuleSets.Contains(ruleSet))
		{
			if (!this.Application.ProductManager.IsProductActivated(Products.Professional)
				&& !OperationDurationAnalysisRuleSetManager.Default.CanAddRuleSet)
			{
				await new MessageDialog()
				{
					Icon = MessageDialogIcon.Warning,
					Message = this.GetResourceObservable("String/DisplayableLogAnalysisRuleSetEditorDialog.CannotAddMoreRuleSetWithoutProVersion"),
				}.ShowDialog(this);
				return;
			}
			OperationDurationAnalysisRuleSetManager.Default.AddRuleSet(ruleSet);
		}

		// close window
		this.Close();
	}


	// Copy rule.
	async Task CopyRule(OperationDurationAnalysisRuleSet.Rule rule)
	{
		// get rule
		var index = this.rules.IndexOf(rule);
		if (index < 0)
			return;
		
		// edit rule
		var selectedOperationName = Utility.GenerateName(rule.OperationName, name =>
			this.rules.FirstOrDefault(it => it.OperationName == name) is not null);
		var newRule = await new OperationDurationAnalysisRuleEditorDialog
		{
			Rule = new OperationDurationAnalysisRuleSet.Rule(rule, selectedOperationName),
		}.ShowDialog<OperationDurationAnalysisRuleSet.Rule?>(this);
		
		// add rule
		if (newRule is not null)
		{
			this.rules.Add(newRule);
			this.ruleListBox.SelectedItem = newRule;
		}
		else
			this.ruleListBox.SelectedItem = rule;
		this.ruleListBox.FocusSelectedItem();
	}


	/// <summary>
	/// Command to copy rule.
	/// </summary>
	public ICommand CopyRuleCommand { get; }


	// Edit rule.
	async Task EditRule(OperationDurationAnalysisRuleSet.Rule rule)
	{
		var index = this.rules.IndexOf(rule);
		if (index < 0)
			return;
		var newRule = await new OperationDurationAnalysisRuleEditorDialog
		{
			Rule = rule,
		}.ShowDialog<OperationDurationAnalysisRuleSet.Rule?>(this);
		if (newRule is not null && newRule != rule)
		{
			this.rules[index] = newRule;
			this.ruleListBox.SelectedItem = newRule;
		}
		else
			this.ruleListBox.SelectedItem = rule;
		this.ruleListBox.FocusSelectedItem();
	}


	/// <summary>
	/// Command to edit rule.
	/// </summary>
	public ICommand EditRuleCommand { get; }


	/// <inheritdoc/>
	protected override void OnClosed(EventArgs e)
	{
		if (this.ruleSet is not null)
			DialogWithEditingRuleSets.Remove(this.ruleSet);
		base.OnClosed(e);
	}


	/// <inheritdoc/>
	protected override void OnOpened(EventArgs e)
	{
		base.OnOpened(e);
		this.SynchronizationContext.Post(() => this.nameTextBox.Focus());
	}


	/// <inheritdoc/>
	protected override void OnOpening(EventArgs e)
	{
		base.OnOpening(e);
		var ruleSet = this.ruleSet;
		if (ruleSet is not null)
		{
			this.iconColorComboBox.SelectedItem = ruleSet.IconColor;
			this.iconComboBox.SelectedItem = ruleSet.Icon;
			this.nameTextBox.Text = ruleSet.Name;
			this.rules.AddAll(ruleSet.Rules);
		}
		else
		{
			this.iconComboBox.SelectedItem = LogProfileIcon.Analysis;
			if (!this.Application.ProductManager.IsProductActivated(Products.Professional))
			{
				this.SynchronizationContext.Post(async () =>
				{
					if (!OperationDurationAnalysisRuleSetManager.Default.CanAddRuleSet)
					{
						await new MessageDialog
						{
							Icon = MessageDialogIcon.Warning,
							Message = this.GetResourceObservable("String/DisplayableLogAnalysisRuleSetEditorDialog.CannotAddMoreRuleSetWithoutProVersion"),
						}.ShowDialog(this);
						this.IsEnabled = false;
						this.SynchronizationContext.PostDelayed(this.Close, 300); // [Workaround] Prevent crashing on macOS.
					}
					else if (!this.PersistentState.GetValueOrDefault(DonotShowRestrictionsWithNonProVersionKey))
					{
						var messageDialog = new MessageDialog
						{
							DoNotAskOrShowAgain = false,
							Icon = MessageDialogIcon.Information,
							Message = this.GetResourceObservable("String/DisplayableLogAnalysisRuleSetEditorDialog.RestrictionsOfNonProVersion"),
						};
						await messageDialog.ShowDialog(this);
						if (messageDialog.DoNotAskOrShowAgain == true)
							this.PersistentState.SetValue(DonotShowRestrictionsWithNonProVersionKey, true);
					}
				});
			}
		}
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


	/// <summary>
	/// Open online documentation.
	/// </summary>
#pragma warning disable CA1822
	public void OpenDocumentation() =>
		Platform.OpenLink("https://carinastudio.net/ULogViewer/LogAnalysis#OperationDurationAnalysis");
#pragma warning restore CA1822


	/// <summary>
	/// Definition set of patterns of rule.
	/// </summary>
	public SyntaxHighlightingDefinitionSet PatternDefinitionSet
	{
		get;
		private set => this.SetAndRaise(PatternDefinitionSetProperty, ref field, value);
	}


	// Remove rule.
	void RemoveRule(OperationDurationAnalysisRuleSet.Rule rule)
	{
		this.rules.Remove(rule);
		this.ruleListBox.Focus();
	}


	/// <summary>
	/// Command to remove rule.
	/// </summary>
	public ICommand RemoveRuleCommand { get; }
	

	/// <summary>
	/// Rules.
	/// </summary>
	public IList<OperationDurationAnalysisRuleSet.Rule> Rules => this.rules;


	/// <summary>
	/// Show dialog to edit given rule set.
	/// </summary>
	/// <param name="parent">Parent window.</param>
	/// <param name="ruleSet">Rule set to edit.</param>
	public static void Show(Avalonia.Controls.Window parent, OperationDurationAnalysisRuleSet? ruleSet)
	{
		// show existing dialog
		if (ruleSet is not null && DialogWithEditingRuleSets.TryGetValue(ruleSet, out var dialog))
		{
			dialog.ActivateAndBringToFront();
			return;
		}

		// show dialog
		dialog = new()
		{
			ruleSet = ruleSet
		};
		if (ruleSet is not null)
			DialogWithEditingRuleSets[ruleSet] = dialog;
		dialog.Show(parent);
	}


	// Update syntax highlighting definition sets to match the theme.
	[MemberNotNull(nameof(PatternDefinitionSet))]
	void UpdateSyntaxHighlightingDefinitionSets()
	{
		this.PatternDefinitionSet = RegexSyntaxHighlighting.CreateDefinitionSet(this.Application);
	}
}
