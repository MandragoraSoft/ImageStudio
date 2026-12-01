# Czat: strumień, sesje, tokeny, rozumowanie, narzędzia MCP

_Kiedy czytać: dotykasz `ChatViewModel`, odpowiedzi strumieniowych, sesji, zużycia tokenów, rozumowania albo MCP._

## Odpowiedzi strumieniowe w czacie

Ustawienie `AppSettings.UseStreaming` (Ustawienia → Aplikacja → "Używaj odpowiedzi strumieniowej", domyślnie włączone). `IAiProvider.ChatStreamAsync(..., onDelta)` ma domyślną implementację (jedno `ChatAsync` i jeden kawałek); dostawcy ją nadpisują: zgodni z OpenAI przez `OpenAiCompat.ChatStreamAsync` (SSE, `stream_options.include_usage`, składanie `tool_calls` po `index`, kawałki rozumowania), ChatGPT własnym strumieniem Responses API. `ChatMessage` jest obserwowalną klasą: `ChatViewModel` dodaje pustą wiadomość asystenta od razu i dopisuje do niej kawałki (`MessageUpdated` przewija widok), a na końcu uzupełnia pełnym wynikiem (`Complete`). Strumień jest w stopce, ale nie przyciemnia okna odpowiedzi (`IActivityTracker.Begin(..., dimResponse: false)`). Uwaga praktyczna: czy tekst napływa stopniowo, zależy od dostawcy i modelu (część modeli UberLLM wysyła cały strumień naraz po zakończeniu generowania).

## Sesje czatu i Stop

- Każda rozmowa to sesja zapisywana po każdej odpowiedzi przez `IChatSessionStore` (`FileChatSessionStore`: `sessions\<id>.json` z rozmową razem z obrazami, rozumowaniem i zużyciem oraz `<id>.meta.json` do listy; id musi być szesnastkowe).
- `ChatViewModel` ma listę `Sessions`, `NewChatCommand` (nowa sesja), `NewIncognitoChatCommand` (sesja incognito: nie jest zapisywana ani listowana, znika po przejściu do innej), `DeleteSessionCommand` i otwieranie przez `SelectedSession`.
- `StopCommand` anuluje trwającą odpowiedź (token idzie do `ChatAsync`/`ChatStreamAsync` i narzędzi); napłynięty tekst zostaje, a brak tekstu przywraca pytanie do pola. Pole `IsSending` blokuje zmianę sesji.
- Rozmowy z edytora promptu używają osobnego `IPromptChatSessionStore` (`FilePromptChatSessionStore`, folder `prompt-chats`), więc nie trafiają do listy zwykłych sesji i nie są zapisywane w trybie „nie zapamiętuj”.
- Id ostatniej rozmowy każdego klucza (`isolated-v1:generate`, `isolated-v1:edit`, `isolated-v1:video`) jest w `UserState.PromptChatSessions`, a `SessionChanged` je aktualizuje. Starsze rozmowy pozostają na dysku, lecz nie są wznawiane, gdyż mogły zawierać dane innych zakładek.
- `ResumeSession(id)` wznawia zapisaną rozmowę; `DiscardIncompleteTurns` (ustawiane przez edytor) przy przerwaniu cofa turę tylko wtedy, gdy nie wykonano żadnego narzędzia.
- Pytanie oraz załączniki wracają do pól bieżącego czatu, ale nie są zapisywane jako szkic po zamknięciu okna.
- Gdy narzędzie już działało, historia wywołań i wyników zostaje, a przerwane wywołanie dostaje wynik `chat.msg.toolStopped`, żeby użytkownik nie powtórzył jego skutków. `RunToolAsync` ponownie zgłasza anulowanie, więc Stop nie staje się błędem narzędzia.

## Powtarzanie promptu (ponów, wyślij ponownie, edytuj, kopiuj do pola)

Kod: `ChatViewModel.Repeat.cs` (komendy), pasek przycisków w szablonie `ChatMessage` (`Views/ChatConversation.xaml`), testy `ChatRepeatTests` i `ChatRepeatViewTests`.

| Akcja (komenda) | Gdzie pokazana | Efekt |
|---|---|---|
| Ponów (`RegenerateReplyCommand`) | tylko ostatnia odpowiedź asystenta bez wywołań narzędzi (`LastReply`) | ucina od poprzedzającej ją wiadomości użytkownika i wysyła ją ponownie |
| Wyślij ponownie (`ResendMessageCommand`) | każda wiadomość użytkownika | ucina od tej wiadomości (włącznie) i wysyła treść i obrazy ponownie |
| Edytuj (`EditMessageCommand`) | każda wiadomość użytkownika | ucina od tej wiadomości; treść i obrazy trafiają do pola, użytkownik wysyła zwykłym Wyślij |
| Kopiuj do pola (`CopyMessageToInputCommand`) | każda wiadomość użytkownika | tylko wstawia treść i obrazy do pola; rozmowa zostaje |

Zasady:
- Wszystkie komendy są wyłączone przy `IsSending`. Wiadomości spoza `Messages` są ignorowane. Wiadomości `tool` nie mają paska.
- `keepInput: true` (Ponów, Wyślij ponownie): szkic w polu nie jest ruszany, a po cofnięciu tury przy błędzie lub Stop treść nie trafia do pustego pola (tylko jest odrzucana).
- Ucinanie zakresu z wiadomością `tool` lub `HasToolCalls` pyta `Confirm` (narzędzia mogły już zmienić pliki, pamięć lub galerię). Bez okna dialogów (`null`) przy takim zakresie nic nie ucina.
- Edytuj i Kopiuj do pola przy niepustym szkicu pytają o nadpisanie. Bez okna dialogów szkicu nie nadpisują.
- Brak dodatkowego zapisu sesji: Edytuj i Kopiuj do pola nie zapisują nic poza zwykłym zapisem po turze. Edytor promptu używa tego samego `ChatConversation`, więc akcje działają też tam.
- `LastReply` to właściwość wyliczana z `Messages`, odświeżana w `RefreshContext` przy każdej zmianie listy. Widok wiąże przyciski przez `SameReferenceToVisibilityConverter` (porównanie referencji, nie treści).

## Zużycie tokenów w czacie

`ChatReply.Usage` (`TokenUsage`: wejście, wyjście, z cache) czyta `OpenAiCompat` z `usage` w kilku formatach (`prompt_tokens_details.cached_tokens`, `prompt_cache_hit_tokens`, `cache_read_input_tokens`); trafia do `ChatMessage.Usage` i jest pokazywane pod odpowiedzią (`UsageText`). Zero oznacza brak trafienia, a brak wartości — brak informacji od dostawcy. Aplikacja nie przechowuje cache modelu: działa on po stronie dostawcy, automatycznie dla wspieranych modeli. Trafienie wymaga zgodnego prefiksu i nie jest gwarantowane; modyfikacja kontekstu lub usunięcie starych obrazów z żądania może go zmienić. Niektórzy dostawcy naliczają koszt zapisu cache.

Oficjalne API OpenAI dostaje `prompt_cache_key`, a OpenRouter `session_id`: identyfikator to losowe id bieżącej sesji, bez treści rozmowy. Jest zachowywany przy wznowieniu, a nowa rozmowa i incognito dostają nowe id. Pola nie są wysyłane do pozostałych dostawców ani niestandardowych adresów kompatybilnych z API. Są tylko wskazówką routingu, a nie przełącznikiem ani gwarancją użycia cache. Zachowano dotychczasowe zasady budowania historii, w tym pomijanie starszych obrazów.

Wskaźnik zużycia kontekstu nad polem wpisywania (`ChatViewModel.ContextUsed`, `ContextText`, `ContextLevel`): zajętość okna z ostatniej odpowiedzi z `usage` (wejście + wyjście). Bez takiej odpowiedzi szacunek `TokenEstimator` (znaki/4) z prefiksem `~`. Limit to `ContextLength` z `ChatModelInfo`, czytany z katalogu przez `OpenAiCompat.ReadContextLength`; dostawcy, którzy go nie podają, zostają z `null` i wskaźnik pokazuje same tokeny. Pasek ucina się na 100%, tekst nie. Ostrzeżenie od 75%, mocniejsze od 90%.

## Rozumowanie w czacie

`IAiProvider.ChatAsync(..., ChatOptions? options)`; `ChatOptions.Parameter` to parametr, który model deklaruje w `supported_parameters` (`ReasoningSupport.ParameterFor`: `reasoning_effort` > `reasoning` > `include_reasoning`), a `OpenAiCompat` wysyła go wg stylu i czyta `reasoning_content`/`reasoning`/`reasoning_details` do `ChatReply.Reasoning` (`ChatMessage.Reasoning`, tylko podgląd, nie wraca do API). `ChatViewModel.SupportsReasoning` pokazuje sterowanie (włącz/wyłącz, poziom low/medium/high) tylko dla takich modeli; wybór jest w `UserState`.

## Czat i narzędzia MCP

`ChatViewModel` + `ToolsViewModel` jako klient narzędzi MCP (`McpToolHost`, konfiguracja w `McpConfig`). Osobno `McpAppServer` (lokalny serwer MCP) wystawia sterowanie aplikacją: stan okna przez `IAppControl` / `AppControlTools` (`MainViewModel.AppControl`) i operacje bez okna przez `StudioApi` / `StudioTools`; oba zestawy łączy `CompositeToolSet`. Pokrycie funkcji i droga do CLI: [app-control-coverage.md](app-control-coverage.md).

Narzędzia są dostępne tylko przy potwierdzonym `ChatModelInfo.SupportsTools == true`. Dla `false` i `null` panel jest wyłączony z wyjaśnieniem, ale konfiguracja i wybory grup nie zmieniają się; tekst nadal można wysłać bez definicji narzędzi. Nieoczekiwane `tool_calls` są odrzucane z błędem. Wcześniejsze wywołania i wyniki są wysyłane do takiego modelu jako tekstowe dane historii, bez zmieniania zapisanej rozmowy i bez ponownego wykonania. Dotyczy to również niezależnej rozmowy edytora promptu i odświeżenia katalogu. Gdy `AcceptsImage == false`, oczekujące obrazy blokują wysyłkę, a tekst i załączniki pozostają w polu; `null` zachowuje dotychczasowe działanie.

## Markdown w odpowiedziach

Odpowiedzi modelu (`ChatMessage.IsAssistant`) pokazuje `MarkdownView` (`RichTextBox` tylko do odczytu), a tekst użytkownika i narzędzi zostaje w zwykłym `TextBox`. `MarkdownRenderer` (Markdig) zamienia Markdown na `FlowDocument`: akapity, nagłówki, bloki kodu (Consolas, bez znaczników ```), listy, cytaty, tabele, listy zadań, pogrubienia, linki. Dokument budowany jest od nowa przy każdej zmianie tekstu (kawałki strumienia). Kolory idą przez `SetResourceReference` (motyw działa bez odświeżania), linki otwierają tylko `http(s)`, a obrazy z sieci nie są pobierane. Wyłączona lista (np. sesje w czasie odpowiedzi) nie może być biała: `ListBox` w `App.xaml` ma własny szablon, bo domyślny maluje stan wyłączony na biało.

## Wbudowane narzędzia czatu (builtin__*)

`BuiltinTools` (`Services`) działa obok serwerów MCP i narzędzi aplikacji (`ToolsViewModel` składa trzy źródła; przełącznik `BuiltinEnabled`, zapis w `UserState.BuiltinToolsEnabled`, domyślnie włączone). Nazwy dla modelu mają przedrostek `builtin__`. Zestaw: `get_datetime` (data, godzina, dzień tygodnia, opcjonalna strefa), `memory_save` / `memory_list` / `memory_delete` (pamięć między sesjami w `memory.json` za `IMemoryStore`, do 200 wpisów po 500 znaków, bez duplikatów) oraz `files_list` / `files_search` (po nazwie i treści, wzorzec `*`/`?`, do 50 wyników i 5 tys. plików, bez dowiązań, plików binarnych i większych niż 2 MB) / `files_read` / `files_write` w jednym folderze roboczym (`Dokumenty\ImageStudio\Workspace`). Pamięć trafia też do instrukcji systemowej: `IToolHost.SystemNote` → `ChatViewModel.BuildHistory`, jako dane (nie polecenia); wpis zapisany przez model nie może więc zmienić zasad, ale użytkownik widzi je w pliku (przycisk "Pamięć") i może je usunąć. Zapis pliku zawsze wymaga zgody (zgoda czatu albo `ConfirmToolCall`). Pliki: tylko ścieżki względne, bez `..`, dysków, strumieni NTFS (`:`) i dowiązań (junction/symlink w drodze do pliku jest odrzucane), bez zapisu plików wykonywalnych i skryptów (`.exe`, `.bat`, `.ps1`, `.lnk`...), odczyt do 100 tys. znaków, zapis do 1 mln, pliki binarne nie są czytane.

Układ projektów jak u dostawców: kontrakt `IChatToolGroup` (`ChatToolInfo`, `ToolArgs`) i `IMemoryStore` są w `ImageStudio.Tools.Core`, a każda grupa w osobnej bibliotece: `ImageStudio.Tools.DateTime` (`DateTimeTools`), `ImageStudio.Tools.Memory` (`MemoryTools`, tu też `SystemNote`) `ImageStudio.Tools.Files` (`FileTools`: list, search, read, write) i `ImageStudio.Tools.Skills` (`SkillTools`, patrz niżej). `BuiltinToolRegistry` (aplikacja) składa grupy, a `BuiltinTools` kieruje wywołania po nazwie i pyta o zgodę przed narzędziami z `Writes` (nazwy muszą być unikalne między grupami). DLL-e grup trafiają do podfolderu `tools\` (build i publish, jak `providers\` i `tabs\`; `PluginsInBundle` wkłada je do exe), a `App` wczytuje je przez `AssemblyLoadContext.Resolving`. Nowa grupa: projekt `ImageStudio.Tools.<Nazwa>` z referencją do `Tools.Core` (namespace `ImageStudio.Services`), klasa `IChatToolGroup`, wpis w `BuiltinToolRegistry`, referencje w `ImageStudio.csproj` (`Private="$(PluginsInBundle)"`), `ImageStudio.Tests.csproj` i `ImageStudio.slnx` oraz testy.

## Rozumowanie ChatGPT

`ChatGptProvider` deklaruje `reasoning_effort` dla modeli konta, chyba że katalog (`supported_reasoning_levels`) podaje pustą listę, i wysyła `reasoning: {effort, summary: "auto"}`; podsumowanie wraca jako `response.reasoning_summary_text.delta` do podglądu rozumowania. Model, który odrzuci parametr (błąd z "reasoning"), dostaje to samo żądanie ponowione bez niego.

## Lista grup narzędzi (włącz/wyłącz)

Panel "Narzędzia" w zakładce Czat pokazuje `ToolsViewModel.ToolGroups`: rozwijane grupy (zestawy wbudowane `datetime`/`memory`/`files`, narzędzia `imagestudio__*` podzielone według przeznaczenia przez `ToolCategories` (Obrazy, Wideo, Głos, Prompty i zestawy, Galeria, Modele i domyślne, Okno aplikacji; nowe narzędzie dopisz do tabeli, bo bez wpisu trafi do "Okno aplikacji", pilnuje tego `ToolCategoryTests`) i każdy połączony serwer MCP, z `McpToolHost.ServerTools`), z polem przy grupie (włącza i wyłącza wszystkie jej narzędzia, stan częściowy = `null`) i polem przy każdym narzędziu.

- Wyłączone narzędzia nie trafiają do modelu (`Tools`), a gdyby model o nie poprosił, `CallAsync` odmawia; grupa bez włączonego narzędzia nie dopisuje też swojej notatki do instrukcji systemowej (`BuiltinTools.SystemNoteFor`).
- Stan to zbiór nazw wyłączonych narzędzi (`UserState.DisabledTools`, zapis przy każdej zmianie): nowe narzędzia, także z serwerów MCP, są domyślnie włączone.
- Przy pierwszym uruchomieniu (brak zapisu) zbiór wynika z dawnych flag: sterowanie aplikacją domyślnie wyłączone, wbudowane włączone; `AppControlEnabled` i `BuiltinEnabled` zostały jako właściwości pochodne ("choć jedno narzędzie grupy włączone", ustawienie zmienia wszystkie).
- Główny przełącznik "Pozwól modelowi używać narzędzi" (`UseTools`) wyłącza wszystko naraz, a bez niego model nie dostaje żadnych narzędzi.
- Wyłączone narzędzie (także z serwera MCP) jest odfiltrowane z `ToolsViewModel.Tools`, więc nie idzie do żądania ani do licznika `Summary`.

Panel pokazuje szacunek kosztu każdego narzędzia (`ToolItem.Tokens`, `TokenEstimator` z "~", suma w `ToolGroupItem.Tokens` tylko dla włączonych); pole szukania (`ToolSearch`) ukrywa narzędzia i grupy bez dopasowania po nazwie lub opisie; "Sortuj wg rozmiaru" (`SortBySize`) układa grupy malejąco. Profile (`SaveProfile` / `ApplyProfile` / `DeleteProfile`) zapamiętują zestaw wyłączonych narzędzi w `UserState.ToolProfiles`: nazwy, których już nie ma, są pomijane, a nowe narzędzia zostają włączone. Tooltip wskaźnika kontekstu pokazuje rozbicie szacunku (`ChatViewModel.ContextBreakdown`: instrukcja, definicje narzędzi, historia, wyniki narzędzi).

Wynik narzędzia z plikiem obrazu (pole `Path` w JSON, także w liście `items`) jest pokazany w bańce narzędzia jako obraz (`ChatViewModel.ToolResultImages`). To tylko widok: do API idą wyłącznie obrazy użytkownika, a w sesji zapisuje się sam JSON (obraz wraca ze ścieżki przy wczytaniu rozmowy).

Zgoda na narzędzia (gdy włączone "Pytaj o zgodę"): czat pyta we własnym oknie, nie w dialogu. `ChatViewModel.InlineApproval` (ustawia `MainViewModel`) wystawia `PendingApproval` (`ToolApproval`: wywołanie i argumenty), a pętla narzędzi czeka na `AnswerApprovalCommand` z wyborem `ApprovalChoice`: `Once`, `Session` (do nowej albo otwartej rozmowy), `Always` (zapis w `state.json`, `AlwaysAllowedTools`) i `Deny`. Zgody trzyma `ToolPermissions` (jedna instancja w `ToolsViewModel.Permissions`, wspólna z czatem); klucz to nazwa narzędzia widoczna dla modelu, a "Zapomnij zgody" w panelu Narzędzia cofa wszystkie. Stop anuluje oczekiwanie. Bez `InlineApproval` (testy) o zgodę pyta wywołanie zwrotne z konstruktora; zapamiętana zgoda wyprzedza oba. Narzędzia kosztowne wołane przez zewnętrznych klientów MCP nadal pytają dialogiem (`IDialogService.ConfirmToolCall`) i nie korzystają z tych zgód.

Długie wyniki narzędzi (`ChatMessage.IsLong`, od `LongLength` = 1200 znaków) mają pasek z przyciskami Zwiń/Rozwiń (`Collapsed` to tylko widok). Dopóki użytkownik nie zdecyduje (`ChatViewModel.CollapseLong` = null, `AskCollapse`), wynik jest rozwinięty i ma przycisk "Zwijaj zawsze"; ten ustawia flagę w `state.json` (`CollapseLongResults`), zwija istniejące wyniki i od tej pory zwija nowe (także w wczytanych rozmowach) bez pytania.

Obrazy w kontekście: do modelu idą tylko obrazy ostatniej wiadomości użytkownika (`BuildHistory`). Starsze są zastępowane notatką z liczbą obrazów, a ich ścieżki (`refs\chat-<skrót>.ext`) zostają w instrukcji systemowej (`AttachmentNote`). Bez tego base64 wszystkich dotychczasowych obrazów wraca w każdym zapytaniu i rozmowa kończy się błędem "za dużo danych". Okno rozmowy dalej pokazuje wszystkie obrazy. Kliknięcie obrazu w rozmowie (`OpenImageCommand`) otwiera go w domyślnej przeglądarce: oryginał, gdy znany jest `ChatImage.SourcePath` (wynik narzędzia), inaczej kopia zapisana w `refs`.

Skile (`ImageStudio.Tools.Skills`, grupa `skills`): zapisane instrukcje do konkretnych zadań, jak skile Claude'a. Skill to plik `skills\<nazwa>\SKILL.md` w katalogu danych (`FileSkillStore`, kontrakt `ISkillStore` w `Tools.Core`): nagłówek `name`/`description` między liniami `---`, potem treść; można go edytować ręcznie (przycisk "Skile" w panelu Narzędzia otwiera folder). Model widzi tylko indeks (nazwa i opis) w instrukcji systemowej (`SkillTools.SystemNote`, liczony przy każdym wysłaniu, więc nowy skill działa od razu), a pełną treść ładuje narzędziem `skill_load`, gdy zadanie pasuje do opisu. Tworzy i poprawia je `skill_save` (ta sama nazwa = edycja, najpierw `skill_load`), usuwa `skill_delete`; oba zapisy mają `Writes`, więc podlegają zgodzie (patrz wyżej). Nazwa to małe litery, cyfry i myślniki (to nazwa folderu, więc nie ma ucieczki poza `skills\`); limity: 100 skili, opis 300 i treść 20000 znaków. Grupa jest dodawana przez `BuiltinToolRegistry.Create(..., skills:)`, a `TestApp` podstawia `MemorySkillStore`.
