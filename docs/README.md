# Dokumentacja projektu PlanPB

**PlanPB** to nazwa aplikacji widoczna dla użytkowników. Repozytorium i projekty w kodzie zachowują nazwę
`degra-parser`.

Dokumentacja przygotowana przed rozbudową projektu o notatki, kalendarz akademicki, konto anonimowe,
eksport do kalendarza i dane nauczycieli. Opisuje, **co** budujemy, **dlaczego** i **w jakiej kolejności**.

Status: **szkic do akceptacji**. Po akceptacji zmiany w zakresie wprowadzamy przez edycję tych plików
(w tym samym PR co kod albo osobnym PR z dokumentacją).

## Spis treści

| Plik | Zawartość |
|---|---|
| [01-wizja-i-zakres.md](01-wizja-i-zakres.md) | Problem, użytkownicy, konkurencja, cele, zakres i to, co poza zakresem |
| [02-wymagania-funkcjonalne.md](02-wymagania-funkcjonalne.md) | Wymagania funkcjonalne z identyfikatorami, priorytetami i kryteriami akceptacji |
| [03-wymagania-niefunkcjonalne.md](03-wymagania-niefunkcjonalne.md) | Wydajność, bezpieczeństwo, prywatność, niezawodność, kompatybilność, utrzymanie |
| [04-architektura.md](04-architektura.md) | Stan obecny, architektura docelowa, model danych, algorytmy, API |
| [05-decyzje.md](05-decyzje.md) | Rejestr decyzji architektonicznych (ADR) z uzasadnieniem i odrzuconymi wariantami |
| [06-testy-i-jakosc.md](06-testy-i-jakosc.md) | Strategia testów, Definition of Done, proces pracy (branche, CI, review) |
| [07-plan-prac.md](07-plan-prac.md) | Kamienie milowe i zadania w kolejności realizacji, z testami i kryteriami ukończenia |
| [08-ryzyka-i-pytania.md](08-ryzyka-i-pytania.md) | Ryzyka, otwarte pytania i założenia do potwierdzenia |

Diagramy (komponenty, ERD bazy, sekwencje synchronizacji i logowania) zostaną dodane po akceptacji
tekstu, w osobnym pliku.

## Słownik

| Pojęcie | Znaczenie |
|---|---|
| **degra** | Serwis WI PB z rozkładami zajęć (`degra.wi.pb.edu.pl/rozklady`), źródło danych |
| **Plan / szablon** | Tygodniowy rozkład zajęć sparsowany z PDF-a jednego kierunku i semestru. Nie zawiera dat |
| **Zajęcia** | Jedna pozycja szablonu, np. „Logika, wykład, grupa Wszyscy, wtorek 11:00–11:45, B5” |
| **Klucz zajęć (`class_key`)** | Stabilny identyfikator zajęć: hash z (przedmiot, typ, grupa). Nie zawiera dnia, godziny, sali ani prowadzącego |
| **Termin (wystąpienie)** | Konkretne odbycie się zajęć w danym dniu, np. „Logika, 14.10.2026, 11:00” |
| **Kalendarz akademicki** | Lista dni semestru z informacją: dzień zajęć czy wolny, typ tygodnia, zamiana dni. Uczelnia publikuje go jako obrazek (tabela tygodni z oznaczeniami I, II, I/II, X i dniami wolnymi na czerwono) |
| **Typ tygodnia** | Oznaczenie tygodnia w kalendarzu akademickim: **I**, **II** (tygodnie naprzemienne), **I/II** (szczegóły: Q-14) albo **X** (tydzień bez zajęć) |
| **Zamiana dni** | Dzień, w którym obowiązuje plan innego dnia tygodnia, np. „środa wg planu piątkowego” |
| **Wzorzec tygodni (`WeekPattern`)** | Oznaczenie zajęć w PDF-ie: blok pełny = co tydzień, trójkątne pole = tylko tydzień I albo tylko tydzień II (domyślnie lewy górny trójkąt = I, konfigurowalne). Ten sam przedmiot może mieć oba trójkąty, np. wykład prowadzony naprzemiennie przez dwie osoby |
| **Pozycja w szablonie (`slot`)** | Jedno miejsce zajęć w tygodniowym szablonie: (`class_key`, dzień, godzina rozpoczęcia, wzorzec tygodni). Wpisy i reguły odnoszą się do pozycji, a nie do samego klucza |
| **Reguła serii** | Korekta użytkownika dla całych zajęć, np. „co tydzień, od 1.10 do 15.11” |
| **Notatka / korekta terminu** | Wpis użytkownika przypięty do jednego terminu: notatka, kolokwium, odwołane, przeniesione |
| **Termin niepewny** | Termin wynikający tylko z oznaczenia w PDF-ie, bez potwierdzenia regułą użytkownika |
| **Konto anonimowe** | Konto bez e-maila i hasła, identyfikowane sekretami (ciasteczko sesji, kod odzyskiwania) |
| **Kod odzyskiwania** | Długi kod pozwalający odzyskać konto, gdy wszystkie urządzenia utraciły sesję |
| **Kod parowania** | Krótki, jednorazowy kod (10 min) do zalogowania nowego urządzenia z poziomu zalogowanego |
| **Synchronizacja (sync)** | Cykliczne pobieranie PDF-ów z degry, parsowanie i zapis zmian |
| **Karencja** | Okres (14 dni), przez który dane powiązane z zajęciami, które zniknęły z planu, są przechowywane przed trwałym usunięciem |
