# Kiosk Sztuka Obiektywu

Laptop z Windows, na którym da się korzystać tylko z jednej strony internetowej.

## Pobranie i uruchomienie

1. Zaloguj się na GitHubie na konto z dostępem do tego repozytorium.
2. Wejdź w **Releases** i pobierz `KioskSztukaObiektywu.exe`.
3. Uruchom plik. Niczego nie trzeba instalować.
4. Plik nie ma podpisu cyfrowego, więc Windows może pokazać ostrzeżenie SmartScreen:
   **Więcej informacji → Uruchom mimo to**.

Wymagany jest Microsoft Edge WebView2 Runtime (jest w Windows 11 i w zaktualizowanym Windows 10).

## Jak używać

1. Wpisz adres strony domowej i hasło administratora kiosku.
2. Windows pyta o hasło administratora komputera raz, przy otwarciu aplikacji. Potem możesz
   uruchamiać i zamykać kiosk bez kolejnych pytań.
   Bez tego hasła kiosk się nie uruchomi.
3. Żeby wyjść, kliknij ikonę wyjścia w prawym górnym rogu i podaj hasło kiosku.

## Pierwszy test na nowym laptopie

1. Uruchom kiosk i sprawdź, że umiesz z niego wyjść hasłem.
2. Sprawdź ekran Ctrl+Alt+Del oraz klawisze Windows.
3. Gdyby nie dało się wyjść, przytrzymaj przycisk zasilania i uruchom laptop ponownie.

## Co jest zablokowane

- Inne domeny, nowe okna, pobieranie, drukowanie, wybór plików, prawy przycisk myszy.
- Klawisze Windows, skróty z Ctrl i Alt, klawisze F, Esc, Print Screen. Polskie znaki (prawy Alt) działają.
- Menedżer zadań, Windows+L, wylogowanie, przełączanie użytkownika,
  zmiana hasła i gesty od krawędzi ekranu.

## Czego nie da się zablokować

- **Ctrl+Alt+Del** otworzy swój ekran (opcje na nim są ukryte, można wrócić przez Anuluj).
- Przycisk zasilania. Po twardym wyłączeniu kiosk się nie uruchamia sam, a blokady cofają się
  przy następnym logowaniu.
- Gesty trzema i czterema palcami na touchpadzie mogą na chwilę pokazać inne okno; kiosk wraca na wierzch.
  Możesz je wyłączyć w Ustawienia → Bluetooth i urządzenia → Touchpad.

## Gdyby blokady zostały

Wyloguj się i zaloguj ponownie (albo uruchom komputer jeszcze raz). Zadanie
`KioskSztukaObiektywu-…` w Harmonogramie zadań przywróci poprzednie ustawienia.

## Dla programisty

```powershell
dotnet test tests/Kiosk.Core.Tests
```

```powershell
dotnet publish src/Kiosk -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

Ikony paska: [Lucide](https://lucide.dev) (ISC). Font: HK Grotesk (OFL).
