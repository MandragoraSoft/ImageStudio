# Spójność zakładek: wspólne i osobne elementy

_Kiedy czytać: dodajesz albo zmieniasz element w zakładce Generowanie, Edycja, Wideo, Czat lub Głos, albo zmieniasz kontrolkę, którą te zakładki współdzielą (`ModelPicker`, `ReferenceList`, `SizePanel`, przycisk akcji, podpowiedzi)._

Tabela jest odczytem faktycznych widoków: `ImageStudio.Tabs.Generate/GenerationPanel.xaml`, `ImageStudio.Tabs.Edit/EditPanel.xaml`, `ImageStudio.Tabs.Video/VideoPanel.xaml`, `ImageStudio.Tabs.Chat/ChatPanel.xaml`, `ImageStudio.Tabs.Voice/VoicePanel.xaml`. Pilnuje jej `ImageStudio.Tests/TabConsistencyTests.cs` (przez `WpfHost.Run`, w drzewie wizualnym).

## Tabela

Legenda: tak = jest w widoku; — = nie ma; „osobne” = inna implementacja w każdej zakładce.

| Element | Generowanie | Edycja | Wideo | Czat | Głos | Wspólne czy osobne |
|---|---|---|---|---|---|---|
| `ModelPicker` z `HasFilters="True"` | tak (1) | tak (1) | tak (1) | tak (1) | tak (2: mowa i rozpoznawanie, `ShowImageFilter="False"`) | wspólne |
| Przycisk akcji przypięty na dole (`DockPanel.Dock=Bottom`, Height 34) | tak (`gen.generate`) | tak (`edit.run`) | tak (`video.generate`) | — (pole wysyłania, patrz niżej) | nie: `Generuj` w treści, pod tekstem | wspólny wzorzec w trzech zakładkach; Głos osobno |
| Podpowiedź `hint.noPrompt` (przypięta na dole) | tak | tak | tak | — | nie | wspólne klucze |
| Podpowiedź `hint.noModel` (przypięta na dole) | tak | tak | tak | — | nie | wspólne klucze |
| Podpowiedź `hint.noImage` | — | tak | — | — | — | osobne (Edycja wymaga obrazu) |
| Przycisk edycji promptu (`common.editPrompt`) + podgląd promptu | tak | tak | tak | — | — | wspólne |
| `ReferenceList` | — | tak (`ShowPrimary=True`, pole URL) | tak (`ShowPrimary=False`) | — | — | wspólna kontrolka |
| Pole URL do referencji | — | tak | — | — | — | osobne (Edycja) |
| `SizePanel` | tak | tak | — | — | — | osobne (Wideo ma czas i proporcje) |
| Czas trwania + proporcje | — | — | tak | — | — | osobne (Wideo) |
| Przyciski zestawów (`common.savePreset`, `common.presets`) | tak | tak | — | — | — | wspólne w Generowaniu i Edycji; Wideo bez |
| Szacunek kosztu (etykieta) | — | — | tak (`VideoEstimateLabel`) | — | tak (`SpeechEstimateLabel`, `TranscriptionPriceLabel`) | otwarty punkt do decyzji |
| Sesje, incognito, narzędzia, rozumowanie | — | — | — | tak | — | osobne (Czat) |
| Ustawienia mowy i rozpoznawania (akordeony) | — | — | — | — | tak | osobne (Głos) |

## Ustalenia z odczytu (rozbieżności do świadomej decyzji)

- **Przyciski zestawów w Generowaniu.** Poprzedni plan zakładał brak zestawów w Generowaniu. Faktycznie `GenerationPanel.xaml` ma `SavePresetCommand` i `OpenPresetsCommand`, tak jak Edycja. Wideo ich nie ma. Tabela opisuje stan faktyczny.
- **Wideo bez `ToolTip="Ctrl+Enter"`.** Przyciski akcji w Generowaniu i Edycji mają podpowiedź skrótu, w Wideo jej nie ma. Nie wiadomo z odczytu samych XAML, czy skrót działa w Wideo; sprawdzić w kodzie zakładki przed dopisaniem tooltipa.
- **Głos bez przypiętej akcji.** Przyciski `Generuj`/`Transkrybuj` są w treści akordeonu, zgodnie z komentarzem w `VoicePanel.xaml` („akcja zaraz pod tekstem i głosem”). Nie mają też podpowiedzi `hint.noPrompt`/`hint.noModel`. To świadomy wybór, nie błąd, ale odbiega od wzorca trzech zakładek.
- **Czat bez pola wysyłania w `ChatPanel.xaml`.** Pole wysyłania nie leży w tym pliku (komentarz w XAML: rozmowa jest w `ChatConversation`, po prawej). Tej części nie czytano; w tabeli to „—”.
- **Szacunek kosztu.** Jest tylko w Wideo i Głosie. Generowanie i Edycja nie mają go w swoich widokach. Nie dopisano funkcji; to otwarty punkt do decyzji (pokazać koszt w Generowaniu i Edycji, czy zostawić jak jest).

## Jak utrzymywać

- Dodajesz zakładkę: wypełnij jej kolumnę w tabeli, zanim ją napiszesz, a potem dopisz asercje do `TabConsistencyTests.cs`. Skill `new-main-tab` ma tę listę kontrolną.
- Zmieniasz wspólny element (`ModelPicker`, `ReferenceList`, `SizePanel`, przycisk akcji, podpowiedzi, przyciski edycji promptu i zestawów): zaktualizuj wiersz tutaj i w `TabConsistencyTests.cs` w tej samej zmianie.
- Dodajesz element tylko do jednej zakładki: wpisz go jako „osobne” z opisem, żeby następna osoba nie wzięła braku za błąd.
- Test pada, gdy ktoś usunie wspólny element albo zmieni jego ustawienia (np. `HasFilters`, `ShowPrimary`, `DockPanel.Dock`). Wtedy najpierw sprawdź, czy zmiana była zamierzona, a dopiero potem popraw test lub tabelę.
