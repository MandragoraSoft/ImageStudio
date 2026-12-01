# Wideo: obrazy referencyjne (rozmiar, podgląd, kolejność) i spójność zakładek

Cel: (1) koniec błędu HTTP 400 „obraz 264×392, model wymaga 300–6000 px”; (2) zakładka Wideo dostaje listę referencji z miniaturami, zmianą kolejności i drag&drop jak zakładka Edycja; (3) lista kontrolna „wspólne / osobne” dla zakładek i test, który ją pilnuje.

Decyzje użytkownika: auto-powiększanie do 300 px (zamiast ostrzeżenia); wspólna kontrolka referencji + checklist (bez wspólnej ramki całej zakładki).

## Etap 1 — skalowanie obrazów wideo (bez UI)

- `ImageStudio/Services/ImageFitter.cs`: nowa `ClampSide(byte[] source, int minSide, int maxSide)` → `(Bytes, Mime, bool Changed)`. Krótszy bok < `minSide` → skala do `minSide` z zachowaniem proporcji (264×392 → 300×446, zaokrąglenie `Math.Round`); dłuższy bok > `maxSide` → skala w dół. W granicach: oryginalne bajty i `MimeOf`. Powiększanie `TransformedBitmap` + `BitmapScalingMode` bez zmian (PNG).
- `StudioContracts.cs` (`StudioDefaults`): `VideoReferenceMinSide = 300`, `VideoReferenceMaxSide = 6000`.
- `StudioApi.GenerateVideoAsync` (linia ~217): po `File.ReadAllBytes` przepuść przez `ClampSide`; gdy zmieniono ≥1 obraz, dodaj ostrzeżenie `Loc.T("video.msg.resized", n)` (klucz PL+EN) do `warnings`. Obejmuje też narzędzia MCP, bo idą tą samą ścieżką.
- Testy (`ImageTests.cs` + `StudioTests.cs` na atrapie dostawcy): 264×392 → 300×446; 1000×1000 bez zmian; 7000×3000 → 6000×2571; wideo z małym obrazem wysyła do `FakeProvider` obraz ≥300 px i zwraca ostrzeżenie.

## Etap 2 — wspólna kontrolka listy referencji

- Nowy `ImageStudio.Shared/Views/ReferenceList.xaml(.cs)` (UserControl) z całym ListBoxem i kodem drag&drop z `EditPanel.xaml.cs` (usunąć stamtąd; kontrolka nie szuka już nazwy `ReferenceList` z zewnątrz).
  - DP: `ItemsSource`, `MoveCommand` (`int[]{from,to}`), `MoveLeftCommand`, `MoveRightCommand`, `RemoveCommand`, `ShowPrimary` (bool; etykieta „podstawowy” przy pierwszym), `AutomationName`.
  - Przyciski ←/→/× używają tych DP (nie `DataContext.<Komenda>`), `CommandParameter={Binding}`.
- `ReferenceThumbnailConverter` przenieść z `ImageStudio.Tabs.Edit` do `ImageStudio.Shared/Views`; zasób `ReferenceThumbnail` rejestruje sama kontrolka.
- `EditPanel.xaml`: zamiast ListBoxa użyć `<views:ReferenceList ShowPrimary="True" .../>` z istniejącymi komendami. Zachowanie bez zmian.
- Test `ReferenceOrderTests` (szuka `ReferenceList` w linii 160) dostosować do nowej kontrolki (`WpfHost.Run`); wszystkie dotychczasowe testy kolejności muszą przejść bez zmiany logiki.

## Etap 3 — zakładka Wideo używa kontrolki

- `MainViewModel.Video.cs`: `MoveVideoAttachmentLeft/Right/MoveVideoAttachment(int[])` z `CanExecute` (analogicznie do `MainViewModel.References.cs`, bez `LoadPrimary`/`SourceImage`); po zmianie odświeżyć `VideoHint`. Kolejność ma znaczenie: 2 obrazy = pierwsza i ostatnia klatka (`VideoRequest.AddPictures`), więc w hintcie dodać `video.msg.orderHint` (PL+EN).
- `VideoPanel.xaml`: lista pionowa (110 px) → `<views:ReferenceList ShowPrimary="False" .../>`; przyciski Dodaj/Wyczyść/Wklej zostają. Brak pola URL (poza zakresem: wideo nie ma dziś ładowania z linku).
- Testy: przesunięcie w `VideoAttachments` (Move, CanExecute na krawędziach), kolejność trafia do `FakeProvider.GenerateVideoAsync` po zmianie, kontrolka w `VideoPanel` renderuje się (`WpfHost.Run`).

## Etap 4 — lista kontrolna i test spójności

- `docs/dev/tab-consistency.md` + wiersz w tabeli „Gdzie czytać dalej” w CLAUDE.md. Treść:

| Element | Generate | Edit | Video | Chat | Voice | Wspólne czy osobne |
|---|---|---|---|---|---|---|
| Przycisk akcji przypięty na dole (Height 34) | tak | tak | tak | — (pole wysyłania) | do ustalenia | wspólny wzorzec |
| Podpowiedzi `hint.noPrompt` / `hint.noModel` | tak | tak | tak | — | do ustalenia | wspólne klucze |
| `ModelPicker` z `HasFilters` + `FiltersContext` | tak | tak | tak | tak | do ustalenia | wspólne |
| Przycisk edycji promptu + podgląd promptu | tak | tak | tak | — | — | wspólne |
| Lista referencji (`ReferenceList`) | — | tak (`ShowPrimary`) | tak | — | — | wspólna kontrolka |
| Pole URL, etykieta „podstawowy”, podgląd w oknie | — | tak | nie | — | — | osobne (Edycja) |
| `SizePanel` | tak | tak | nie (czas + proporcje) | — | — | osobne w Wideo |
| Presety | — | tak | — | — | — | osobne |
| Szacunek kosztu | tak/do ustalenia | do ustalenia | tak | — | — | wspólny, sprawdzić |
| Sesje, incognito, narzędzia | — | — | — | tak | — | osobne (Czat) |

  (Komórki „do ustalenia” wypełnić przy implementacji po odczycie `GenerationPanel.xaml`, `VoicePanel.xaml`, `ChatPanel.xaml`.)
- `ImageStudio.Tests/TabConsistencyTests.cs` (`WpfHost.Run`): dla każdej zakładki z listy sprawdza w drzewie wizualnym obecność wspólnych elementów (ModelPicker z `HasFilters`, przycisk akcji w dolnym `DockPanel`, `ReferenceList` w Edit i Video) oraz brak ich tam, gdzie mają być osobne. Test padnie, gdy ktoś doda zakładkę lub usunie element bez aktualizacji listy.

## Weryfikacja końcowa

`dotnet build ImageStudio.slnx`, `dotnet test ImageStudio.Tests`, `pwsh tools/Check-Translations.ps1 -Strict`. Testów na żywo (płatnych) nie uruchamiać.

## Wykonanie

Etapy 1→4 kolejno przez subagentów Haiku (nie równolegle w jednym katalogu); po każdym główna sesja sprawdza build, testy i diff.
