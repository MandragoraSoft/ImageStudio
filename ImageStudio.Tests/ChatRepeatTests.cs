using System.Threading;
using ImageStudio.Services;
using ImageStudio.ViewModels;

namespace ImageStudio.Tests;

// Powtarzanie promptu: ponów, wyślij ponownie, edytuj i wyślij, kopiuj do pola (zasady: docs/superpowers/plans/chat-repeat-prompt.md)
public sealed class ChatRepeatTests
{
    private static (ChatViewModel Vm, FakeProvider Provider, FakeDialogs Dialogs) Create()
    {
        var n = 0;
        var provider = new FakeProvider { OnChat = (_, _) => $"odp{++n}" };
        var dialogs = new FakeDialogs();
        var vm = new ChatViewModel(() => provider, ["m1"], (_, _) => { }, "", null, null, new ChatImageSupport(dialogs, _ => null, () => 1536))
        {
            SelectedModel = "m1",
        };
        return (vm, provider, dialogs);
    }

    private static async Task Ask(ChatViewModel vm, string text, byte[]? image = null)
    {
        if (image is not null) vm.Attachments.Add(new ChatImage(image, "image/png"));
        vm.Input = text;
        await vm.SendCommand.ExecuteAsync(null);
    }

    private static (string Role, string Content)[] Shape(ChatViewModel vm) =>
        vm.Messages.Select(m => (m.Role, m.Content)).ToArray();

    [Fact]
    public async Task Regenerate_replaces_the_last_reply_and_keeps_the_draft()
    {
        var (vm, provider, dialogs) = Create();
        await Ask(vm, "pytanie");
        vm.Input = "szkic";

        await vm.RegenerateReplyCommand.ExecuteAsync(vm.Messages[1]);

        Assert.Equal([("user", "pytanie"), ("assistant", "odp2")], Shape(vm));
        Assert.Equal(["user"], provider.LastMessages.Select(m => m.Role));
        Assert.Equal("pytanie", provider.LastMessages[0].Content);
        Assert.Equal("szkic", vm.Input);
        Assert.Equal(0, dialogs.ConfirmCount);
    }

    [Fact]
    public async Task Regenerate_works_only_for_the_last_reply()
    {
        var (vm, provider, _) = Create();
        await Ask(vm, "pierwsze");
        await Ask(vm, "drugie");
        var calls = provider.ChatCalls;

        await vm.RegenerateReplyCommand.ExecuteAsync(vm.Messages[1]);

        Assert.Equal(calls, provider.ChatCalls);
        Assert.Equal(4, vm.Messages.Count);
    }

    [Fact]
    public async Task Last_reply_is_only_a_reply_without_tool_calls()
    {
        var (vm, _, _) = Create();
        await Ask(vm, "pytanie");
        Assert.Same(vm.Messages[1], vm.LastReply);

        vm.Messages.Add(new ChatMessage("assistant", "", [new ToolCall("1", "files_list", "{}")]));

        Assert.Null(vm.LastReply);
    }

    [Fact]
    public async Task Resend_cuts_from_the_message_and_sends_it_again()
    {
        var (vm, provider, _) = Create();
        await Ask(vm, "pierwsze");
        await Ask(vm, "drugie");

        await vm.ResendMessageCommand.ExecuteAsync(vm.Messages[0]);

        Assert.Equal([("user", "pierwsze"), ("assistant", "odp3")], Shape(vm));
        Assert.Equal(["user"], provider.LastMessages.Select(m => m.Role));
        Assert.Equal("pierwsze", provider.LastMessages[0].Content);
    }

    [Fact]
    public async Task Edit_moves_text_and_images_to_the_input_without_sending()
    {
        var (vm, provider, _) = Create();
        await Ask(vm, "pierwsze");
        var image = TestImages.Png(8, 8);
        await Ask(vm, "drugie", image);
        var calls = provider.ChatCalls;

        vm.EditMessageCommand.Execute(vm.Messages[2]);

        Assert.Equal([("user", "pierwsze"), ("assistant", "odp1")], Shape(vm));
        Assert.Equal("drugie", vm.Input);
        Assert.Equal(image, Assert.Single(vm.Attachments).Bytes);
        Assert.Equal(calls, provider.ChatCalls);
    }

    [Fact]
    public async Task Edit_with_a_non_empty_draft_asks_first_and_refusal_changes_nothing()
    {
        var (vm, _, dialogs) = Create();
        await Ask(vm, "pytanie");
        vm.Input = "szkic";
        dialogs.ConfirmAnswer = false;

        vm.EditMessageCommand.Execute(vm.Messages[0]);

        Assert.Equal("szkic", vm.Input);
        Assert.Equal(2, vm.Messages.Count);
        Assert.Equal(1, dialogs.ConfirmCount);
    }

    [Fact]
    public async Task Copy_keeps_the_conversation_and_asks_before_overwriting_a_draft()
    {
        var (vm, provider, dialogs) = Create();
        await Ask(vm, "pytanie");
        vm.Input = "szkic";
        dialogs.ConfirmAnswer = false;

        vm.CopyMessageToInputCommand.Execute(vm.Messages[0]);

        Assert.Equal("szkic", vm.Input);
        Assert.Equal(2, vm.Messages.Count);
        Assert.Equal(1, dialogs.ConfirmCount);

        dialogs.ConfirmAnswer = true;
        vm.CopyMessageToInputCommand.Execute(vm.Messages[0]);

        Assert.Equal("pytanie", vm.Input);
        Assert.Equal(2, vm.Messages.Count);
        Assert.Equal(2, dialogs.ConfirmCount);
        Assert.Equal(1, provider.ChatCalls);
    }

    [Fact]
    public async Task Cutting_a_range_with_tool_calls_asks_first_and_refusal_changes_nothing()
    {
        var (vm, provider, dialogs) = Create();
        vm.Messages.Add(new ChatMessage("user", "pytanie"));
        vm.Messages.Add(new ChatMessage("assistant", "", [new ToolCall("1", "files_list", "{}")]));
        vm.Messages.Add(new ChatMessage("tool", "wynik", ToolCallId: "1", ToolName: "files_list"));
        vm.Messages.Add(new ChatMessage("assistant", "gotowe"));
        dialogs.ConfirmAnswer = false;

        await vm.RegenerateReplyCommand.ExecuteAsync(vm.Messages[3]);

        Assert.Equal(4, vm.Messages.Count);
        Assert.Equal(1, dialogs.ConfirmCount);
        Assert.Equal(0, provider.ChatCalls);

        dialogs.ConfirmAnswer = true;
        await vm.RegenerateReplyCommand.ExecuteAsync(vm.Messages[3]);

        Assert.Equal([("user", "pytanie"), ("assistant", "odp1")], Shape(vm));
        Assert.Equal(1, provider.ChatCalls);
    }

    [Fact]
    public void Without_dialogs_a_range_with_tool_calls_is_not_cut_and_a_draft_is_not_overwritten()
    {
        var provider = new FakeProvider { OnChat = (_, _) => "ok" };
        var vm = new ChatViewModel(() => provider, ["m1"], (_, _) => { }, "") { SelectedModel = "m1" };
        vm.Messages.Add(new ChatMessage("user", "pytanie"));
        vm.Messages.Add(new ChatMessage("assistant", "", [new ToolCall("1", "files_list", "{}")]));
        vm.Messages.Add(new ChatMessage("tool", "wynik", ToolCallId: "1", ToolName: "files_list"));
        vm.Messages.Add(new ChatMessage("assistant", "gotowe"));

        vm.ResendMessageCommand.Execute(vm.Messages[0]);
        Assert.Equal(4, vm.Messages.Count);

        vm.Input = "szkic";
        vm.CopyMessageToInputCommand.Execute(vm.Messages[0]);
        Assert.Equal("szkic", vm.Input);
    }

    [Fact]
    public async Task Failed_resend_keeps_the_draft_in_the_input()
    {
        var (vm, provider, _) = Create();
        await Ask(vm, "pytanie");
        provider.OnChat = (_, _) => throw new InvalidOperationException("boom");
        vm.Input = "szkic";

        await vm.ResendMessageCommand.ExecuteAsync(vm.Messages[0]);

        Assert.Equal("szkic", vm.Input);
        Assert.Empty(vm.Messages);
        Assert.False(vm.IsSending);
    }

    [Fact]
    public async Task Stopped_regenerate_keeps_the_draft_in_the_input()
    {
        var (vm, provider, _) = Create();
        await Ask(vm, "pytanie");
        provider.Gate = ct => Task.Delay(Timeout.Infinite, ct);
        vm.Input = "szkic";

        var send = vm.RegenerateReplyCommand.ExecuteAsync(vm.Messages[1]);
        vm.StopCommand.Execute(null);
        await send;

        Assert.Equal("szkic", vm.Input);
        Assert.Empty(vm.Messages);
        Assert.False(vm.IsSending);
    }

    [Fact]
    public async Task Repeat_commands_are_disabled_while_sending()
    {
        var (vm, provider, _) = Create();
        await Ask(vm, "pytanie");
        provider.Gate = ct => Task.Delay(Timeout.Infinite, ct);
        vm.Input = "dalej";

        var send = vm.SendCommand.ExecuteAsync(null);

        Assert.True(vm.IsSending);
        Assert.False(vm.RegenerateReplyCommand.CanExecute(vm.Messages[1]));
        Assert.False(vm.ResendMessageCommand.CanExecute(vm.Messages[0]));
        Assert.False(vm.EditMessageCommand.CanExecute(vm.Messages[0]));
        Assert.False(vm.CopyMessageToInputCommand.CanExecute(vm.Messages[0]));

        vm.CopyMessageToInputCommand.Execute(vm.Messages[0]);
        Assert.Equal("", vm.Input);

        vm.StopCommand.Execute(null);
        await send;
    }

    [Fact]
    public async Task Messages_not_in_the_conversation_are_ignored()
    {
        var (vm, _, _) = Create();
        await Ask(vm, "pytanie");

        vm.EditMessageCommand.Execute(new ChatMessage("user", "obca"));
        vm.CopyMessageToInputCommand.Execute(null);

        Assert.Equal(2, vm.Messages.Count);
        Assert.Equal("", vm.Input);
    }
}
