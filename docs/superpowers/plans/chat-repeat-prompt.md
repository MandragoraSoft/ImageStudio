# Czat: powtarzanie promptu (ponów, wyślij ponownie, edytuj, kopiuj do pola)

Dziś wiadomość czatu nie ma żadnych akcji. Cel: cztery akcje wybrane przez użytkownika oraz potwierdzenie przed ucięciem rozmowy z wywołaniami narzędzi.

## Zachowanie

| Akcja | Gdzie | Efekt |
|---|---|---|
| Ponów odpowiedź | ostatnia odpowiedź asystenta (bez `ToolCalls`) | ucina rozmowę od poprzedzającej ją wiadomości użytkownika i wysyła ją ponownie |
| Wyślij ponownie | każda wiadomość użytkownika | ucina rozmowę od tej wiadomości (włącznie) i wysyła jej treść i obrazy ponownie |
| Edytuj i wyślij | każda wiadomość użytkownika | ucina od tej wiadomości, treść i obrazy trafiają do `Input`/`Attachments`; użytkownik poprawia i wysyła zwykłym Wyślij |
| Kopiuj do pola | każda wiadomość użytkownika | tylko wstawia treść i obrazy do pola; bez ucinania |

Zasady wspólne:
- Wszystkie wyłączone przy `IsSending` (dodać komendy do `NotifyCanExecuteChangedFor` przy `IsSending`).
- Ucinanie obejmuje wszystko od wskazanej wiadomości do końca. Gdy usuwany zakres zawiera wiadomość `tool` lub `HasToolCalls`, najpierw `Confirm` (tekst: narzędzia mogły już zmienić pliki, pamięć lub galerię, model może to powtórzyć). Brak zgody = nic się nie dzieje. Dialog: `ChatImageSupport.Dialogs` (`_images?.Dialogs`); bez niego (null) w takim przypadku nie ucinaj.
- „Edytuj” i „Kopiuj do pola” przy niepustym szkicu w polu (tekst lub załączniki) pytają `Confirm` o nadpisanie.
- „Wyślij ponownie” i „Ponów” nie ruszają szkicu w `Input`/`Attachments`: do `SendMessageAsync` dochodzi parametr `keepInput` (przy `fromInput: true` nie czyści pól; w `catch` przy cofnięciu tury nie wpisuje treści do pustego `Input`, tylko ją odrzuca). Narzędzia zostają włączone jak przy zwykłym wysłaniu.
- Obrazy wiadomości są kopiowane (`ToList()`), nie współdzielone z ucinaną wiadomością.
- Edytor promptu (`PromptEditorWindow`) używa tego samego `ChatConversation`, więc akcje pojawią się też tam; ma działać z `DiscardIncompleteTurns`.
- Sesja zapisuje się jak dotąd w `finally` po turze (bez dodatkowych zapisów).

## Etap 1: ViewModel i testy (bez XAML)

- `ImageStudio/ViewModels/ChatViewModel.cs` (albo nowy plik partial `ChatViewModel.Repeat.cs`, jeśli klasa jest `partial`): komendy `RegenerateReply(ChatMessage?)`, `ResendMessage(ChatMessage?)`, `EditMessage(ChatMessage?)`, `CopyMessageToInput(ChatMessage?)`; wspólny pomocnik ucinania z potwierdzeniem; parametr `keepInput` w `SendMessageAsync`. Adresowanie przez `Messages.IndexOf(msg)` (wiadomości nie mają id).
- `IsLastReply` dla szablonu: wiadomość jest ostatnią odpowiedzią asystenta bez `ToolCalls` (ostatni element `Messages`, `Role == "assistant"`). Jeśli `ChatMessage` jest obserwowalny, dodaj właściwość odświeżaną z `Messages.CollectionChanged`/końca tury; w przeciwnym razie wystaw w VM `LastReply` (ChatMessage?) i użyj go w XAML przez porównanie. Wybierz prostsze, nie zmieniaj kontraktu `ChatMessage` w Providers.Core bez potrzeby.
- Klucze (PL+EN, `Loc.T`): `chat.repeat.regenerate`, `chat.repeat.resend`, `chat.repeat.edit`, `chat.repeat.copy` (+ `.tip` jeśli potrzebne), `chat.repeat.confirmTools`, `chat.repeat.confirmDraft`.
- Testy w `ImageStudio.Tests` (wzorzec: `ChatViewModelTests.Create()`, `StreamingTests`, `FakeProvider.LastMessages`, `FakeDialogs`; bez sieci i UI):
  - Ponów: po jednej wymianie wysyła do `FakeProvider` historię z tym samym promptem, bez starej odpowiedzi; w `Messages` jedna nowa odpowiedź; szkic w `Input` nietknięty.
  - Wyślij ponownie wcześniejszej wiadomości przy 2 wymianach: ucięcie do tej wiadomości, druga wymiana znika.
  - Edytuj: `Input` i `Attachments` dostają treść i obrazy, `Messages` uciętą; brak wysyłki.
  - Kopiuj: `Messages` bez zmian, `Input` ustawiony; przy niepustym szkicu `Confirm` (odmowa = bez zmian).
  - Zakres z narzędziami: `Confirm` wywołany; odmowa = `Messages` bez zmian, zgoda = ucięcie.
  - Błąd/Stop podczas ponowienia nie kasuje szkicu w `Input`.
  - Komendy wyłączone przy `IsSending` (`FakeProvider.Gate`).
- Zaktualizować `FakeDialogs` tylko jeśli zmieni się `IDialogService` (nie powinno).

## Etap 2: widok i dokumentacja

- `ImageStudio/Views/ChatConversation.xaml` (szablon `ChatMessage`, po `UsageText`): pasek małych przycisków `SecondaryButton` (Padding 8,1, font 11, wzorzec `ToggleCollapseCommand`): dla `IsUser` Wyślij ponownie / Edytuj / Kopiuj do pola; dla ostatniej odpowiedzi Ponów. `Command="{Binding DataContext.XCommand, RelativeSource={RelativeSource AncestorType=UserControl}}"`, `CommandParameter="{Binding}"`. Bez `ContextMenu` (spójnie z resztą).
- Test widoku (wzorzec `SessionTests` linia ~429 i `StreamingTests.Conversation_view_follows_a_message`): przyciski są przy wiadomości użytkownika, „Ponów” tylko przy ostatniej odpowiedzi i znika po nowej wymianie; widok działa też w `PromptEditorWindow` (smoke).
- `docs/dev/chat.md`: sekcja o powtarzaniu (zasady z góry, szczególnie `keepInput` i potwierdzenie przy narzędziach). Jeśli narzędzia MCP aplikacji mają listę pokrycia, sprawdzić `docs/dev/app-control-coverage.md` i zapisać decyzję (brak potrzeby / brakuje).

## Weryfikacja końcowa

`dotnet build ImageStudio.slnx`, `dotnet test ImageStudio.Tests` (bez testów na żywo), `pwsh tools/Check-Translations.ps1 -Strict`.

## Wykonanie

Etap 1 → 2 kolejno przez subagentów Haiku; po każdym główna sesja sprawdza build, testy i diff.
