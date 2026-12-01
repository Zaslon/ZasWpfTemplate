using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Services;
using ZasWpfTemplate.ViewModels;

namespace ZasWpfTemplate.Tests;

public class OverlayViewModelTests
{
    [Fact]
    public void Settings_CopiesValues_AndReportsChanges()
    {
        var vm = new SettingsViewModel(new AppSettings { Language = "en", Theme = AppTheme.Dark, HighContrast = true, WindowWidth = 1000 });

        Assert.Equal(("en", AppTheme.Dark, true, 1000.0), (vm.Language, vm.Theme, vm.HighContrast, vm.WindowWidth));
        Assert.Equal("en", vm.SelectedLanguage!.Code);
        Assert.Equal(Languages.All, vm.AvailableLanguages);

        var changed = 0;
        vm.Changed += () => changed++;
        vm.SelectedLanguage = Languages.All.First(l => l.Code == "ja");
        Assert.Equal("ja", vm.Language);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Settings_LanguageChangeRaisesSelectedLanguage()
    {
        var vm = new SettingsViewModel(new AppSettings());
        var raised = new List<string?>();
        vm.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        vm.Language = "en";
        Assert.Contains(nameof(vm.SelectedLanguage), raised);
    }

    [Fact]
    public void Choice_NumbersItsChoices()
    {
        var vm = new ChoiceViewModel(new ConfirmSpec("T", "M", new[] { new ConfirmChoice("yes", true), new ConfirmChoice("no", false) }));
        Assert.Equal(("T", "M"), (vm.Title, vm.Message));
        Assert.Equal(new[] { new ChoiceItem("yes", true, 0), new ChoiceItem("no", false, 1) }, vm.Choices);
    }

    [Fact]
    public void Main_WindowTitleShowsAppNameAndDirtyMark()
    {
        var main = new MainViewModel(new AppSettings(), () => { });
        Assert.Equal(Strings.App_Name, main.WindowTitle);

        main.IsDirty = true;
        Assert.Equal($"{Strings.App_Name} *", main.WindowTitle);
    }
}
