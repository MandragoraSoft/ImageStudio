using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ImageStudio.Localization;
using ImageStudio.Services;
using ImageStudio.Views;

namespace ImageStudio.Tests;

// Załączniki wideo: kolejność zmienia się jak referencje w Edycji, a kolejność trafia do modelu (pierwsza i ostatnia klatka)
public sealed class VideoReferenceOrderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "is-video-refs-tests-" + Guid.NewGuid().ToString("N"));

    public VideoReferenceOrderTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    private string Picture(string name, int width, int height)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, TestImages.Png(width, height));
        return path;
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in FindAll<T>(child)) yield return nested;
        }
    }

    private static void Flush(Dispatcher d) => d.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static FakeProvider VideoWithImages() => new()
    {
        ImageCatalog = new ImageModels([], []),
        VideoCatalog = [new ImageModelInfo("vid/img", null, false, ["text", "image"])],
        OnGenerateVideo = (_, _, _, _, _) => new ImageResult([1, 2, 3], null),
    };

    [Fact]
    public void Video_attachments_move_and_refuse_moves_past_the_edges()
    {
        Sta.Run(() =>
        {
            var a = Picture("a.png", 40, 20);
            var b = Picture("b.png", 30, 30);
            var c = Picture("c.png", 20, 40);
            var vm = TestApp.CreateVm(new FakeProvider(), new FakeDialogs { PickResult = [a, b, c] });
            vm.AddVideoAttachmentsCommand.Execute(null);
            var first = vm.VideoAttachments[0];
            var last = vm.VideoAttachments[2];

            Assert.False(vm.MoveVideoAttachmentLeftCommand.CanExecute(first));
            Assert.False(vm.MoveVideoAttachmentRightCommand.CanExecute(last));
            Assert.False(vm.MoveVideoAttachmentLeftCommand.CanExecute(null));
            Assert.True(vm.MoveVideoAttachmentRightCommand.CanExecute(first));

            vm.MoveVideoAttachmentLeftCommand.Execute(last);
            Assert.Equal([a, c, b], vm.VideoAttachments.Select(r => r.Path));
            vm.MoveVideoAttachmentRightCommand.Execute(vm.VideoAttachments[0]);
            Assert.Equal([c, a, b], vm.VideoAttachments.Select(r => r.Path));

            // Indeksy poza zakresem i przesunięcie o zero nic nie zmieniają
            vm.MoveVideoAttachmentCommand.Execute([0, 0]);
            vm.MoveVideoAttachmentCommand.Execute([5, 0]);
            vm.MoveVideoAttachmentCommand.Execute([-1, 1]);
            Assert.Equal([c, a, b], vm.VideoAttachments.Select(r => r.Path));
        });
    }

    [Fact]
    public void Hint_explains_order_for_two_images_and_follows_count_changes()
    {
        Sta.Run(() =>
        {
            var a = Picture("a.png", 40, 20);
            var b = Picture("b.png", 30, 30);
            var provider = VideoWithImages();
            using var app = TestApp.Create(provider: provider, dialogs: new FakeDialogs { PickResult = [a, b] });
            var vm = app.Vm;
            vm.InitializeAsync().GetAwaiter().GetResult();
            vm.SelectedVideoModel = vm.VideoModels.Single(m => m.Id == "vid/img");

            vm.AddVideoAttachmentsCommand.Execute(null);
            Assert.Equal(Loc.T("video.msg.orderHint"), vm.VideoHint);

            vm.MoveVideoAttachmentLeftCommand.Execute(vm.VideoAttachments[1]);
            Assert.Equal(Loc.T("video.msg.orderHint"), vm.VideoHint);

            vm.RemoveVideoAttachmentCommand.Execute(vm.VideoAttachments[0]);
            Assert.Equal(Loc.T("video.msg.attachmentsHint", 1), vm.VideoHint);
        });
    }

    [Fact]
    public async Task Video_sends_attachments_in_the_changed_order()
    {
        await WpfHost.RunAsync(async () =>
        {
            var big = Picture("big.png", 1000, 1000);
            var small = Picture("small.png", 800, 800);
            var provider = VideoWithImages();
            using var app = TestApp.Create(provider: provider, dialogs: new FakeDialogs { PickResult = [big, small] });
            var vm = app.Vm;
            await vm.InitializeAsync();
            vm.VideoPrompt = "fala";
            vm.SelectedVideoModel = vm.VideoModels.Single(m => m.Id == "vid/img");
            vm.AddVideoAttachmentsCommand.Execute(null);
            vm.MoveVideoAttachmentLeftCommand.Execute(vm.VideoAttachments[1]);

            await vm.GenerateVideoCommand.ExecuteAsync(null);

            Assert.Equal([(800, 800), (1000, 1000)], provider.LastVideoAttachments!.Select(a => TestImages.Size(a.Bytes)));
        });
    }

    [Fact]
    public void Video_panel_shows_the_shared_reference_list_with_thumbnails_and_no_primary_label()
    {
        WpfHost.Run(() =>
        {
            var a = Picture("a.png", 40, 20);
            var b = Picture("b.png", 30, 30);
            using var app = TestApp.Create(dialogs: new FakeDialogs { PickResult = [a, b] });
            var vm = app.Vm;
            vm.AddVideoAttachmentsCommand.Execute(null);
            var panel = new ImageStudio.Tabs.Video.VideoPanel { DataContext = vm };
            var window = new Window { Content = panel, Width = 600, Height = 800, ShowInTaskbar = false };
            try
            {
                window.Show();
                Flush(window.Dispatcher);

                var control = Assert.Single(FindAll<ReferenceList>(panel));
                var list = Assert.Single(FindAll<ListBox>(control));
                Assert.Same(vm.VideoAttachments, list.ItemsSource);
                Assert.Equal(2, list.Items.Count);
                Assert.Equal(2, FindAll<Image>(list).Count(image => image.Source is not null));
                Assert.DoesNotContain(FindAll<TextBlock>(list), text => text.Text == Loc.T("edit.refs.primary") && text.Visibility == Visibility.Visible);

                var tile = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
                var left = FindAll<Button>(tile).Single(button => AutomationProperties.GetName(button) == Loc.T("edit.refs.moveLeft"));
                Assert.True(left.IsEnabled);
                left.Command.Execute(left.CommandParameter);
                Assert.Equal([b, a], vm.VideoAttachments.Select(r => r.Path));
                Flush(window.Dispatcher);

                var remove = FindAll<Button>((ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1))
                    .Single(button => AutomationProperties.GetName(button) == Loc.T("edit.refs.remove"));
                remove.Command.Execute(remove.CommandParameter);
                Assert.Equal(b, Assert.Single(vm.VideoAttachments).Path);
            }
            finally { window.Close(); }
        });
    }
}
