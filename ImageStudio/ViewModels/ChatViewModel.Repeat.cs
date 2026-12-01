using CommunityToolkit.Mvvm.Input;
using ImageStudio.Localization;
using ImageStudio.Services;

namespace ImageStudio.ViewModels;

// Powtarzanie promptu: ponów odpowiedź, wyślij wiadomość ponownie, edytuj i wyślij, kopiuj do pola.
// Adresowanie przez Messages.IndexOf (wiadomości nie mają id); ucinanie od wskazanej wiadomości do końca.
public sealed partial class ChatViewModel
{
    // Ostatnia wiadomość rozmowy, jeśli to odpowiedź asystenta bez wywołań narzędzi (tylko ją wolno ponowić)
    public ChatMessage? LastReply => Messages.Count > 0 && Messages[^1] is { Role: "assistant", HasToolCalls: false } last ? last : null;

    private bool CanChangeHistory => !IsSending;

    [RelayCommand(CanExecute = nameof(CanChangeHistory))]
    private async Task RegenerateReply(ChatMessage? message)
    {
        if (IsSending || message is null || !ReferenceEquals(message, LastReply)) return;
        var user = UserMessageBefore(Messages.IndexOf(message));
        if (user < 0) return;

        var prompt = Messages[user];
        var question = prompt.Content;
        var images = prompt.Images?.ToList() ?? new List<ChatImage>();
        if (!TruncateHistory(user)) return;
        await SendMessageAsync(question, images, fromInput: true, keepInput: true);
    }

    [RelayCommand(CanExecute = nameof(CanChangeHistory))]
    private async Task ResendMessage(ChatMessage? message)
    {
        var index = UserMessageIndex(message);
        if (index < 0) return;

        var question = Messages[index].Content;
        var images = Messages[index].Images?.ToList() ?? new List<ChatImage>();
        if (!TruncateHistory(index)) return;
        await SendMessageAsync(question, images, fromInput: true, keepInput: true);
    }

    // Wiadomość wraca do pola (z obrazami) i ucina rozmowę; użytkownik poprawia ją i wysyła zwykłym Wyślij
    [RelayCommand(CanExecute = nameof(CanChangeHistory))]
    private void EditMessage(ChatMessage? message)
    {
        var index = UserMessageIndex(message);
        if (index < 0 || !ConfirmReplaceDraft()) return;

        var source = Messages[index];
        var content = source.Content;
        var images = source.Images?.ToList() ?? new List<ChatImage>();
        if (!TruncateHistory(index)) return;
        LoadIntoInput(content, images);
    }

    // Tylko wstawia treść i obrazy do pola; rozmowa zostaje
    [RelayCommand(CanExecute = nameof(CanChangeHistory))]
    private void CopyMessageToInput(ChatMessage? message)
    {
        var index = UserMessageIndex(message);
        if (index < 0 || !ConfirmReplaceDraft()) return;

        var source = Messages[index];
        LoadIntoInput(source.Content, source.Images?.ToList() ?? new List<ChatImage>());
    }

    private int UserMessageIndex(ChatMessage? message)
    {
        if (IsSending || message is null) return -1;
        var index = Messages.IndexOf(message);
        return index >= 0 && Messages[index].Role == "user" ? index : -1;
    }

    private int UserMessageBefore(int index)
    {
        for (var i = index - 1; i >= 0; i--)
            if (Messages[i].Role == "user") return i;
        return -1;
    }

    // Niepusty szkic nie znika bez pytania; bez okna dialogów (null) nie nadpisujemy go wcale
    private bool ConfirmReplaceDraft()
    {
        if (string.IsNullOrWhiteSpace(Input) && Attachments.Count == 0) return true;
        return _images?.Dialogs.Confirm(Loc.T("chat.repeat.confirmDraft"), Loc.T("chat.repeat.title")) == true;
    }

    // Ucina wiadomości od indeksu do końca. Gdy zakres zawiera narzędzia, najpierw pytamy: ich skutki już nastąpiły.
    // Bez okna dialogów (null) przy takim zakresie nie ucinamy
    private bool TruncateHistory(int from)
    {
        if (Messages.Skip(from).Any(m => m.Role == "tool" || m.HasToolCalls)
            && _images?.Dialogs.Confirm(Loc.T("chat.repeat.confirmTools"), Loc.T("chat.repeat.title")) != true)
            return false;

        while (Messages.Count > from) Messages.RemoveAt(Messages.Count - 1);
        return true;
    }

    private void LoadIntoInput(string content, List<ChatImage> images)
    {
        Input = content;
        Attachments.Clear();
        foreach (var image in images) Attachments.Add(image);
    }
}
