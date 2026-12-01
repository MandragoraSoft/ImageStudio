using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ImageStudio.Services;
using ImageStudio.Views;

namespace ImageStudio.Tests;

// Widok powtarzania promptu: przyciski pod wiadomościami (ChatConversation), "Ponów" tylko przy ostatniej odpowiedzi
public sealed class ChatRepeatViewTests
{
    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in FindAll<T>(child)) yield return nested;
        }
    }

    private static List<Button> Visible(DependencyObject root, string label) =>
        FindAll<Button>(root).Where(b => (b.Content as string) == label && b.IsVisible).ToList();

    private static void Pump(Window window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    [Fact]
    public void Resend_edit_and_copy_sit_under_user_messages_and_retry_under_the_last_reply()
    {
        WpfHost.Run(() =>
        {
            using var app = TestApp.Create();
            var chat = app.Vm.Chat;
            chat.Messages.Add(new ChatMessage("user", "pytanie"));
            chat.Messages.Add(new ChatMessage("assistant", "odpowiedz"));
            var window = new Window { Content = new ChatConversation { DataContext = chat }, ShowInTaskbar = false };
            window.Show();
            Pump(window);

            Assert.Single(Visible(window, "Wyślij ponownie"));
            Assert.Single(Visible(window, "Edytuj"));
            Assert.Single(Visible(window, "Kopiuj do pola"));
            var retry = Assert.Single(Visible(window, "Ponów"));
            Assert.Same(chat.Messages[1], retry.DataContext);
            window.Close();
        });
    }

    [Fact]
    public void Retry_moves_to_the_new_last_reply_after_another_exchange()
    {
        WpfHost.Run(() =>
        {
            using var app = TestApp.Create();
            var chat = app.Vm.Chat;
            chat.Messages.Add(new ChatMessage("user", "pierwsze"));
            chat.Messages.Add(new ChatMessage("assistant", "odp1"));
            var window = new Window { Content = new ChatConversation { DataContext = chat }, ShowInTaskbar = false };
            window.Show();
            Pump(window);
            Assert.Single(Visible(window, "Ponów"));

            chat.Messages.Add(new ChatMessage("user", "drugie"));
            chat.Messages.Add(new ChatMessage("assistant", "odp2"));
            Pump(window);

            var retry = Assert.Single(Visible(window, "Ponów"));
            Assert.Same(chat.Messages[3], retry.DataContext);
            Assert.Equal(2, Visible(window, "Wyślij ponownie").Count);
            window.Close();
        });
    }

    [Fact]
    public void Tool_messages_have_no_repeat_buttons()
    {
        WpfHost.Run(() =>
        {
            using var app = TestApp.Create();
            var chat = app.Vm.Chat;
            chat.Messages.Add(new ChatMessage("user", "pytanie"));
            chat.Messages.Add(new ChatMessage("assistant", "", [new ToolCall("1", "files_list", "{}")]));
            chat.Messages.Add(new ChatMessage("tool", "wynik", ToolCallId: "1", ToolName: "files_list"));
            var window = new Window { Content = new ChatConversation { DataContext = chat }, ShowInTaskbar = false };
            window.Show();
            Pump(window);

            Assert.Empty(Visible(window, "Ponów"));
            Assert.Single(Visible(window, "Wyślij ponownie"));
            Assert.DoesNotContain(FindAll<Button>(window), b => b.IsVisible && b.DataContext is ChatMessage { Role: "tool" });
            window.Close();
        });
    }
}
