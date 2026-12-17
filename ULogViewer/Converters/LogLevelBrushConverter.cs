using Avalonia.Data.Converters;
using Avalonia.Media;
using CarinaStudio.Collections;
using CarinaStudio.ULogViewer.Logs;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace CarinaStudio.ULogViewer.Converters;

/// <summary>
/// <see cref="IValueConverter"/> to convert from <see cref="LogLevel"/> to <see cref="IBrush"/>.
/// </summary>
/// <remarks>As <see cref="IMultiValueConverter"/>, the first value is <see cref="LogLevel"/> and the others, such as theme variant, are used only to trigger converting again.</remarks>
class LogLevelBrushConverter : IValueConverter, IMultiValueConverter
{
	/// <summary>
	/// Default instance for background.
	/// </summary>
	public static readonly LogLevelBrushConverter Background = new(IAvaloniaApplication.Current, "Background");
	/// <summary>
	/// Default instance for foreground.
	/// </summary>
	public static readonly LogLevelBrushConverter Foreground = new(IAvaloniaApplication.Current, "Foreground");


	// Fields.
	readonly IAvaloniaApplication app;
	readonly string prefix;


	// Constructor.
	LogLevelBrushConverter(IAvaloniaApplication app, string prefix)
	{
		this.app = app;
		this.prefix = prefix;
	}


	/// <inheritdoc/>
	public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
		values.IsNotEmpty() ? this.Convert(values[0], targetType, parameter, culture) : null;


	// Convert.
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is LogLevel level && targetType == typeof(IBrush))
		{
			var state = parameter as string;
			if (string.IsNullOrEmpty(state))
				return this.app.FindResourceOrDefault<IBrush>($"Brush/ULogViewer.LogLevel.{level}.{this.prefix}");
			return this.app.FindResourceOrDefault<IBrush>($"Brush/ULogViewer.LogLevel.{level}.{this.prefix}.{state}");
		}
		return null;
	}


	// Convert back.
	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => null;
}