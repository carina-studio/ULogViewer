using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CarinaStudio.AppSuite;
using System;
using System.ComponentModel;

namespace CarinaStudio.ULogViewer.ViewModels;

/// <summary>
/// Application information.
/// </summary>
class AppInfo : AppSuite.ViewModels.ApplicationInfo
{
    // Constructor.
    public AppInfo()
    {
        // setup badges
        var isProVersion = this.Application.ProductManager.Let(it =>
            !it.IsMock && it.IsProductActivated(ULogViewer.Products.Professional));
        if (isProVersion)
            this.SetValue(BadgesProp, [ this.Application.FindResourceOrDefault<IImage?>("Image/Icon.Professional").AsNonNull() ]);

        // setup banner image
        this.UpdateBannerImage();
    }


    /// <inheritdoc/>
    public override Uri GitHubProjectUri => new("https://github.com/carina-studio/ULogViewer");


    /// <inheritdoc/>
    protected override void OnApplicationPropertyChanged(PropertyChangedEventArgs e)
    {
        // call base
        base.OnApplicationPropertyChanged(e);

        // update banner image
        if (e.PropertyName == nameof(IAppSuiteApplication.EffectiveThemeMode))
            this.UpdateBannerImage();
    }


    // Update banner image to match the theme mode.
    void UpdateBannerImage()
    {
        var baseUri = $"avares://{this.Application.Assembly.GetName().Name}";
        using var bannerImageStream = this.Application.EffectiveThemeMode == ThemeMode.Dark
            ? AssetLoader.Open(new($"{baseUri}/AppInfoBanner-Dark.png"))
            : AssetLoader.Open(new($"{baseUri}/AppInfoBanner-Light.png"));
        this.SetValue(BannerImageProp, new Bitmap(bannerImageStream));
    }


    /// <inheritdoc/>
    public override Uri WebsiteUri => new("https://carinastudio.net/ULogViewer/");
}