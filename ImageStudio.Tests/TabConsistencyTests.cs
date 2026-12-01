using System.Windows;
using System.Windows.Controls;
using ImageStudio.Localization;
using ImageStudio.Views;

namespace ImageStudio.Tests;

// Spójność zakładek: wspólne elementy są tam, gdzie mówi tabela w docs/dev/tab-consistency.md, osobne tylko tam, gdzie tabela ich wymaga.
// Zmiana wspólnego elementu = aktualizacja tabeli i tego testu.
public sealed class TabConsistencyTests
{
    // Drzewo logiczne: widać w nim całą zawartość zakładki bez pokazywania okna (drzewo wizualne rozwija się dopiero po layoucie)
    private static IEnumerable<T> FindAll<T>(object root) where T : class
    {
        if (root is T match) yield return match;
        if (root is not DependencyObject) yield break;
        foreach (var child in LogicalTreeHelper.GetChildren((DependencyObject)root))
            foreach (var nested in FindAll<T>(child)) yield return nested;
    }

    private static void AssertCount<T>(string tab, UserControl panel, int expected, string what) where T : class
    {
        var found = FindAll<T>(panel).Count();
        Assert.True(found == expected, $"Zakładka {tab}: oczekiwano {expected} × {what}, znaleziono {found}");
    }

    private static void AssertModelPickers(string tab, UserControl panel, int expected)
    {
        var pickers = FindAll<ModelPicker>(panel).ToList();
        Assert.True(pickers.Count == expected, $"Zakładka {tab}: oczekiwano {expected} wyborów modelu, znaleziono {pickers.Count}");
        Assert.True(pickers.All(p => p.HasFilters), $"Zakładka {tab}: każdy wybór modelu musi mieć filtry (HasFilters=true)");
    }

    // Przycisk akcji i podpowiedzi są bezpośrednimi dziećmi dolnego DockPanelu (poza przewijanym formularzem)
    private static DockPanel PinnedDock(string tab, UserControl panel)
    {
        Assert.True(panel.Content is DockPanel, $"Zakładka {tab}: korzeń musi być DockPanel z przypiętą akcją na dole");
        return (DockPanel)panel.Content;
    }

    private static void AssertPinnedAction(string tab, UserControl panel, string textKey)
    {
        var dock = PinnedDock(tab, panel);
        var action = dock.Children.OfType<Button>().SingleOrDefault();
        Assert.True(action is not null, $"Zakładka {tab}: brak przycisku akcji w DockPanel");
        Assert.True(DockPanel.GetDock(action) == Dock.Bottom, $"Zakładka {tab}: przycisk akcji nie jest przypięty na dole (DockPanel.Dock=Bottom)");
        Assert.True(Equals(action.Content, Loc.T(textKey)), $"Zakładka {tab}: przycisk akcji ma inny tekst niż {textKey}");
    }

    private static void AssertHint(string tab, UserControl panel, string key)
    {
        var text = Loc.T(key);
        var hint = PinnedDock(tab, panel).Children.OfType<TextBlock>().Any(t => t.Text == text && DockPanel.GetDock(t) == Dock.Bottom);
        Assert.True(hint, $"Zakładka {tab}: brak podpowiedzi {key} przypiętej na dole");
    }

    private static void AssertButton(string tab, UserControl panel, string textKey, bool expected, string what)
    {
        var text = Loc.T(textKey);
        var has = FindAll<Button>(panel).Any(b => Equals(b.Content, text));
        Assert.True(has == expected, expected
            ? $"Zakładka {tab}: brak przycisku {what}"
            : $"Zakładka {tab}: nie powinna mieć przycisku {what}");
    }

    [Fact]
    public void Generate_edit_and_video_share_model_filters_pinned_action_hints_and_prompt_editing()
    {
        WpfHost.Run(() =>
        {
            var generate = new ImageStudio.Tabs.Generate.GenerationPanel();
            AssertModelPickers("Generowanie", generate, 1);
            AssertPinnedAction("Generowanie", generate, "gen.generate");
            AssertHint("Generowanie", generate, "hint.noPrompt");
            AssertHint("Generowanie", generate, "hint.noModel");
            AssertButton("Generowanie", generate, "common.editPrompt", true, "edycji promptu");

            var edit = new ImageStudio.Tabs.Edit.EditPanel();
            AssertModelPickers("Edycja", edit, 1);
            AssertPinnedAction("Edycja", edit, "edit.run");
            AssertHint("Edycja", edit, "hint.noPrompt");
            AssertHint("Edycja", edit, "hint.noImage");
            AssertHint("Edycja", edit, "hint.noModel");
            AssertButton("Edycja", edit, "common.editPrompt", true, "edycji promptu");

            var video = new ImageStudio.Tabs.Video.VideoPanel();
            AssertModelPickers("Wideo", video, 1);
            AssertPinnedAction("Wideo", video, "video.generate");
            AssertHint("Wideo", video, "hint.noPrompt");
            AssertHint("Wideo", video, "hint.noModel");
            AssertButton("Wideo", video, "common.editPrompt", true, "edycji promptu");
        });
    }

    [Fact]
    public void Reference_list_is_in_edit_with_primary_label_and_in_video_without_it_but_not_in_generate()
    {
        WpfHost.Run(() =>
        {
            AssertCount<ReferenceList>("Generowanie", new ImageStudio.Tabs.Generate.GenerationPanel(), 0, "ReferenceList");

            var edit = new ImageStudio.Tabs.Edit.EditPanel();
            var editList = FindAll<ReferenceList>(edit).ToList();
            Assert.True(editList.Count == 1, $"Zakładka Edycja: oczekiwano 1 × ReferenceList, znaleziono {editList.Count}");
            Assert.True(editList[0].ShowPrimary, "Zakładka Edycja: ReferenceList musi mieć ShowPrimary=true (etykieta „podstawowy”)");

            var video = new ImageStudio.Tabs.Video.VideoPanel();
            var videoList = FindAll<ReferenceList>(video).ToList();
            Assert.True(videoList.Count == 1, $"Zakładka Wideo: oczekiwano 1 × ReferenceList, znaleziono {videoList.Count}");
            Assert.True(!videoList[0].ShowPrimary, "Zakładka Wideo: ReferenceList musi mieć ShowPrimary=false");
        });
    }

    [Fact]
    public void Size_panel_is_in_generate_and_edit_but_not_in_video_which_has_time_and_aspect_instead()
    {
        WpfHost.Run(() =>
        {
            AssertCount<SizePanel>("Generowanie", new ImageStudio.Tabs.Generate.GenerationPanel(), 1, "SizePanel");
            AssertCount<SizePanel>("Edycja", new ImageStudio.Tabs.Edit.EditPanel(), 1, "SizePanel");
            AssertCount<SizePanel>("Wideo", new ImageStudio.Tabs.Video.VideoPanel(), 0, "SizePanel");
        });
    }

    [Fact]
    public void Presets_are_in_generate_and_edit_but_not_in_video()
    {
        WpfHost.Run(() =>
        {
            AssertButton("Generowanie", new ImageStudio.Tabs.Generate.GenerationPanel(), "common.presets", true, "zestawów");
            AssertButton("Edycja", new ImageStudio.Tabs.Edit.EditPanel(), "common.presets", true, "zestawów");
            AssertButton("Wideo", new ImageStudio.Tabs.Video.VideoPanel(), "common.presets", false, "zestawów");
        });
    }

    [Fact]
    public void Chat_and_voice_use_model_pickers_with_filters_voice_has_two_sections()
    {
        WpfHost.Run(() =>
        {
            AssertModelPickers("Czat", new ImageStudio.Tabs.Chat.ChatPanel(), 1);
            AssertModelPickers("Głos", new ImageStudio.Tabs.Voice.VoicePanel(), 2);
        });
    }
}
