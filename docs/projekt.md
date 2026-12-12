# Projekt: Kiosk Sztuka Obiektywu

## Po co
Laptop z Windows udostępniony ludziom, na którym da się korzystać wyłącznie z jednej strony.

## Uzgodnione
- Panel ustawień: strona domowa, dodatkowe domeny, czas bezczynności, hasło administratora. Czyszczenie danych i blokady Windows są zawsze włączone.
- Kiosk na pełnym ekranie: wstecz, dalej, odśwież, home; data i godzina; wyjście na hasło.
- Tylko domena strony domowej (z subdomenami) i domeny dodatkowe. Bez PPM, skrótów, nowych okien, pobierania.
- Po bezczynności (domyślnie 5 min) powrót na start.
- Brak autostartu. Brak blokady po błędnych hasłach.
- Twarde wyłączenie laptopa: po starcie kiosku nie ma, blokady systemowe cofają się, hasło można ustawić od nowa.
- Konto kiosku bez uprawnień; hasło administratora Windows podawane w oknie UAC przy starcie.
- Repozytorium prywatne, jeden plik .exe.

## Podejścia
1. **.NET WPF + WebView2 (wybrane)**: natywny hak klawiatury, silnik Edge jest w Windows.
2. Electron: cięższy, hak klawiatury wymaga modułu natywnego.
3. Windows Assigned Access: brak własnego paska, ograniczone w edycji Home.

## Jak
- Aplikacja działa jako zwykły użytkownik. Blokady rejestru zakłada uprawniony "strażnik"
  (ten sam exe z `--guard`), uruchamiany raz przy otwarciu aplikacji. Włącza blokady przy starcie
  kiosku i cofa je po wyjściu, także gdy aplikacja padnie.
- Zadanie "przy logowaniu" (SYSTEM) ze skryptem w Program Files cofa blokady po twardym wyłączeniu.
- Ctrl+Alt+Del nie da się zablokować; na tym ekranie ukryte są Menedżer zadań, blokada, wylogowanie,
  przełączanie użytkownika i zmiana hasła.
