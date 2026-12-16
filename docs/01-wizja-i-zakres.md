# 1. Wizja i zakres

## 1.1 Problem

Studenci Wydziału Informatyki PB mają dwa źródła planu zajęć:

- **degra**: rozkłady w PDF-ach dla całego kierunku i semestru. PDF zawiera wszystkie grupy naraz,
  słabo czyta się go na telefonie i nie ma dat, tylko tygodniowy szablon.
- **USOS**: plan z datami i eksportem iCal, ale bez możliwości dopisania własnych informacji.
  Wymaga logowania i jest niewygodny na telefonie.

Żadne z nich nie uwzględnia tego, co student wie z zajęć, a czego nie ma w oficjalnym planie:

- prowadzący zmienia rytm zajęć („co tydzień, ale tylko do połowy semestru” zamiast „co dwa tygodnie”),
- zajęcia są odwołane albo przeniesione,
- w danym terminie jest kolokwium albo egzamin.

Kiedy plan na degrze się zmienia, nikt o tym nie informuje: trzeba samemu zauważyć różnicę w PDF-ie.

## 1.2 Cel produktu

Aplikacja webowa (mobile-first), która:

1. pokazuje **plan tylko dla moich grup, z konkretnymi datami**, wygenerowany z planu z degry i kalendarza akademickiego,
2. pozwala **poprawić rzeczywistość** (reguły serii, odwołania, przeniesienia) i **dopisać notatki** do terminów,
3. **sama aktualizuje się**, gdy zmienia się plan na degrze, przenosi notatki i informuje o zmianach,
4. udostępnia plan jako **subskrybowany kalendarz** (iPhone, Google Calendar), który zawiera korekty i notatki,
5. pokazuje **konsultacje prowadzących** przy zajęciach.

## 1.3 Użytkownicy

| Persona | Opis | Najważniejsze potrzeby |
|---|---|---|
| **Student (główny)** | Studia stacjonarne na WI PB, korzysta głównie z telefonu | Szybko zobaczyć, co ma dziś i jutro; mieć plan w kalendarzu telefonu; zapisać kolokwia |
| **Student planujący** | Jak wyżej, ale planuje tydzień na komputerze | Widok tygodnia, eksport, notatki |
| **Starosta** (w przyszłości) | Przekazuje grupie informacje o zmianach | Jedno miejsce na korekty dla całej grupy (backlog, FR-RULE-04) |
| **Opiekun projektu** | Autor i administrator | Prosta obsługa: kalendarz akademicki raz na semestr, monitoring synchronizacji |

## 1.4 Konkurencja i wyróżniki

| Funkcja | degra (PDF) | degra „Rozkład spersonalizowany” | USOS | **PlanPB** |
|---|---|---|---|---|
| Plan dla moich grup | nie | tak (lista tekstowa, trzeba wpisać numery grup) | tak | tak |
| Oznaczenie tygodni I/II | tak (trójkątne pola) | **nie** | tak | tak |
| Konkretne daty | nie | nie | tak | tak |
| Dni wolne i typy tygodni w datach | nie | nie | tak | tak |
| Własne korekty terminów | nie | nie | nie | **tak** |
| Notatki do terminów | nie | nie | nie | **tak** |
| Informacja o zmianach planu | nie | nie | nie | **tak** |
| Subskrypcja kalendarza z korektami | nie | nie | tylko plan | **tak** |
| Konsultacje prowadzących przy zajęciach | osobna strona | nie | nie | **tak** |
| Wygodny widok na telefonie | nie | średnio | średnio | **tak** |

Wnioski:

- Wyróżnikami są korekty, notatki, informowanie o zmianach i kalendarz zawierający te dane.
  Sam „plan dla grupy” nie wystarczy jako powód korzystania z aplikacji.
- Funkcje, które degra już dobrze realizuje (plan nauczyciela, zajętość sal), **wykorzystujemy przez linki
  albo dane z degry** zamiast budować je od nowa.
- Rozkład spersonalizowany degry (`page=student`) jest listą tekstową dla jednego zestawu grup. Nie zawiera
  oznaczeń tygodni I/II, struktury grup ani skrótów przedmiotów, a jedno zapytanie zwraca plan tylko jednego
  zestawu grup. Dlatego głównym źródłem danych pozostaje PDF (ADR-014), a rozkład spersonalizowany może
  służyć do kontroli poprawności parsera (T1.10).

### Charakter projektu

Projekt portfolio, niekomercyjny (bez reklam i opłat), dla znajomych z uczelni i chętnych studentów WI PB.
Korzysta z danych publicznie dostępnych na degrze bez logowania. Nie jest oficjalnym serwisem Politechniki
Białostockiej i wyraźnie to komunikuje (NFR-EXT-04).

## 1.5 Zakres

### W zakresie

- Plany studiów stacjonarnych WI PB dostępne na degrze jako PDF. Na start kilka wybranych kierunków
  (lista w konfiguracji), z możliwością dodania kolejnych bez zmian w kodzie.
- Synchronizacja planów z degry, wykrywanie zmian.
- Kalendarz akademicki utrzymywany ręcznie (raz na semestr).
- Plan spersonalizowany z datami, widok tygodnia i „teraz / następne”.
- Konto anonimowe: kod odzyskiwania, parowanie urządzeń.
- Notatki i korekty pojedynczych terminów, reguły serii.
- Eksport `.ics` (jednorazowy) i subskrypcja kalendarza.
- Dane nauczycieli z degry: dopasowanie nazwisk, konsultacje, link do planu nauczyciela.
- PWA (instalacja na ekranie głównym).

### Poza zakresem (świadomie)

| Pomysł | Powód |
|---|---|
| Wyszukiwarka wolnych sal | Degra ma taką funkcję i sama zastrzega, że jest „poglądowa”: sale bywają zajęte z powodów spoza planu. Nie mamy lepszych danych. Najwyżej link do degry |
| Własna wyszukiwarka nauczycieli | Degra ma wygodny plan nauczyciela. Linkujemy do niego i pobieramy dane o konsultacjach |
| Konta z e-mailem i hasłem | Dodatkowe dane osobowe (RODO), wysyłka maili, reset haseł. Konto anonimowe wystarcza |
| Tryb offline z zapisem i późniejszą synchronizacją | Rozwiązywanie konfliktów to dużo pracy przy małym zysku. Odczyt offline: tak (PWA, opcjonalnie) |
| Aplikacja natywna | PWA + subskrypcja kalendarza pokrywają potrzeby |
| Integracja z USOS | Brak publicznego API dla tego zastosowania, wymaga logowania użytkownika |
| Studia niestacjonarne i podyplomowe | Inny format planów (zjazdy z datami). Do rozważenia później |
| Korekty współdzielone w grupie, passkey, powiadomienia push | Backlog, po zrealizowaniu zakresu podstawowego |

## 1.6 Miary sukcesu

| Miara | Cel po pierwszym semestrze działania |
|---|---|
| Poprawność parsowania | 0 znanych błędów parsowania w planach z zakresu; każdy błąd ma test regresyjny |
| Aktualność | Zmiana w PDF-ie widoczna w aplikacji w ≤ 30 min |
| Utrata danych użytkowników | 0 przypadków utraty notatek przez zmianę planu lub błąd synchronizacji |
| Użycie (orientacyjnie) | Aktywni użytkownicy z co najmniej 2 roczników; subskrypcje kalendarza > 30% kont |

Aplikacja nie zbiera analityki o użytkownikach. Miary użycia liczymy z bazy (liczba kont aktywnych w ostatnich
30 dniach, liczba aktywnych subskrypcji), bez śledzenia zachowań.
