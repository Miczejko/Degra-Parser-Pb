# 5. Rejestr decyzji (ADR)

Format: kontekst → decyzja → konsekwencje → odrzucone warianty. Status każdej decyzji: **przyjęta**,
chyba że zaznaczono inaczej. Zmiana decyzji = nowy wpis, który zastępuje stary (bez usuwania historii).

---

## ADR-001: Plan z degry jest szablonem, terminy generujemy z kalendarza akademickiego

**Kontekst.** PDF-y zawierają tygodniowy rozkład bez dat. Notatki, eksport do kalendarza i widok tygodnia wymagają konkretnych terminów.

**Decyzja.** Terminy powstają z połączenia: szablon z PDF-a + kalendarz akademicki + korekty użytkownika
(algorytm D w [04-architektura.md](04-architektura.md)). Terminów nie zapisujemy w bazie, tylko generujemy przy odczycie.

**Konsekwencje.** Zmiana kalendarza lub planu natychmiast obowiązuje we wszystkich widokach i w kalendarzu.
Generator musi być szybki (NFR-PERF-01) i dobrze przetestowany.

**Odrzucone.** Materializacja terminów w tabeli: trzeba by je przeliczać przy każdej zmianie planu, kalendarza lub reguły.

---

## ADR-002: Kalendarz akademicki jako jawna lista dni w pliku JSON w repozytorium

**Kontekst.** Typy tygodni (I, II, I/II, X) i dni wolne są publikowane jako jeden obrazek na stronie głównej degry.
Przerwy i tygodnie I/II łamią prostą naprzemienność.

**Decyzja.** Plik JSON na semestr, o strukturze odpowiadającej obrazkowi (lista tygodni z typem, dni wolne),
rozwijany przy starcie do tabeli `academic_days`. Typ zapisany jawnie dla każdego tygodnia.

**Konsekwencje.** Każdy semestr ma inny kalendarz, więc co semestr trzeba odczytać nowy obrazek i wdrożyć plik.
Narzędzie `calendar-import` (T1.11) generuje plik z kolorów komórek; człowiek sprawdza wynik na podglądzie w PR. Walidacja pliku
wyłapuje braki (tydzień bez typu, nakładające się zakresy).
Zmiana przechodzi przez PR i jest wersjonowana. Zamiany dni (1–2 w roku, tylko w przypisie harmonogramu rektora)
są poza zakresem (Q-14).

**Odrzucone.** Wyliczanie typu tygodnia wzorem (błędy po przerwach i przy tygodniach I/II); automatyczne odczytywanie
obrazka przez OCR cyfr (zawodne i zbędne: daty wynikają z pozycji komórki i daty startu, a typy tygodni z kolorów); panel administracyjny (koszt budowy nieproporcjonalny do jednej
edycji na semestr).

---

## ADR-003: Tożsamość zajęć: `class_key` = (przedmiot, typ, grupa)

**Kontekst.** Przy zmianie planu zajęcia zwykle zmieniają termin, a nie przestają istnieć. Notatki muszą to przetrwać.

**Decyzja.** Klucz bez dnia, godziny, sali i prowadzącego. Kilka pozycji w tygodniu rozróżnia godzina rozpoczęcia (`starts_at`)
oraz wzorzec tygodni (`week_pattern`): ten sam wykład może mieć dwie pozycje o tej samej godzinie, w tygodniu I i II,
z różnymi prowadzącymi (przykład w `isi5.pdf`).

**Konsekwencje.** Zmiana nazwy przedmiotu w PDF-ie (np. poprawka literówki) wygląda jak usunięcie i dodanie zajęć.
Łagodzi to karencja (ADR-006). Zmiana funkcji normalizacji wymaga migracji danych.

**Odrzucone.** Klucz z dniem i godziną (każde przesunięcie gubi notatki); dopasowanie rozmyte po nazwie (nieprzewidywalne).

---

## ADR-004: Wpis jest przypięty do konkretnego terminu; przy zmianie planu przesuwamy tylko przyszłe

**Kontekst.** Notatka dotyczy konkretnego dnia (kolokwium 17.11), nie zajęć ogólnie.

**Decyzja.** Wpis = (`class_key`, data, godzina). Przy przesunięciu zajęć wpisy z datą ≥ dzień synchronizacji
przenosimy na ten sam tydzień w nowym dniu. Wpisy z przeszłości zostają.
Gdy termin docelowy nie istnieje: status `needs_review`, decyzja użytkownika.

**Konsekwencje.** Każdy wpis jest jednoznaczny; historia pozostaje prawdziwa. Synchronizacja jest bardziej złożona (algorytm C).

**Odrzucone.** Przenoszenie wszystkich wpisów (fałszuje przeszłość); usuwanie wpisów przy każdej zmianie (utrata danych).

---

## ADR-005: Reguły serii przechowujemy jako reguły, nie jako zbiór pojedynczych korekt

**Kontekst.** „Co tydzień do połowy semestru” można zapisać jako regułę albo jako kilkanaście pojedynczych korekt.

**Decyzja.** Reguła (`every | week1 | week2 | dates` + zakres dat). Pojedyncze terminy obsługują wpisy.

**Konsekwencje.** Przy przesunięciu dnia reguła zakresowa nie wymaga zmian. Jedno miejsce do edycji wzorca.

**Odrzucone.** Materializacja reguły w pojedyncze korekty (niespójności, przesuwanie wielu rekordów).

---

## ADR-006: Miękkie usuwanie z karencją 14 dni

**Kontekst.** Zajęcia mogą „zniknąć” z powodu poprawki nazwy w PDF-ie albo chwilowego błędu.

**Decyzja.** Automatyczne usunięcie ustawia `deleted_at`; trwałe usunięcie po 14 dniach. Powrót zajęć w karencji przywraca wpisy.

**Odrzucone.** Natychmiastowe usuwanie (jedna zła synchronizacja kasuje dane wszystkich); bezterminowe przechowywanie (śmieci w bazie).

---

## ADR-007: Konto anonimowe z sekretami w osobnej tabeli, sesja w ciasteczku `HttpOnly`

**Kontekst.** Subskrypcja kalendarza wymaga danych po stronie serwera. Nie chcemy e-maili i haseł (RODO, wysyłka maili).
Safari usuwa localStorage po 7 dniach bez wizyty.

**Decyzja.** Konto bez danych osobowych, tworzone przy pierwszym zapisie. Sesja w ciasteczku ustawianym przez
serwer (`HttpOnly; Secure; SameSite=Lax`). Odzyskiwanie kodem odzyskiwania, nowe urządzenia przez kod parowania.
Wszystkie sekrety w `user_secrets` jako hash SHA-256 (sekrety o wysokiej entropii nie wymagają wolnych funkcji typu bcrypt).

**Konsekwencje.** Utrata wszystkich urządzeń i kodu odzyskiwania = utrata konta (akceptowalne: dane semestralne).
API i frontend muszą działać pod jedną domeną. Kolejne metody logowania (passkey) to nowy `kind` w tabeli.

**Odrzucone.** Token w localStorage (kasowany przez Safari, podatny na XSS); konta e-mail (dane osobowe, koszt);
tylko localStorage bez backendu (brak subskrypcji kalendarza i synchronizacji między urządzeniami).

---

## ADR-008: Brak zapisu offline

**Decyzja.** Zapisy wymagają połączenia. Odczyt offline opcjonalnie przez PWA (FR-APP-03).

**Odrzucone.** Local-first z synchronizacją (rozwiązywanie konfliktów, duży koszt przy małym zysku).

---

## ADR-009: Dane nauczycieli z degry zamiast własnej wyszukiwarki

**Kontekst.** Degra ma wygodny plan nauczyciela (`page=nau`) z listą ID i czytelnym maszynowo HTML-em, zawierającym też konsultacje.

**Decyzja.** Nie budujemy wyszukiwarki nauczycieli. Pobieramy listę i konsultacje raz na dobę, dopasowujemy nazwiska i linkujemy do degry.

**Konsekwencje.** Zależność od struktury HTML degry (NFR-EXT-03, testy na zapisanych plikach HTML).

---

## ADR-010: Brak funkcji wolnych sal

**Decyzja.** Nie implementujemy. Degra ma tę funkcję z zastrzeżeniem „charakter poglądowy”: sale bywają zajęte
z powodów spoza planu. Najwyżej link do degry (FR-APP-06).

---

## ADR-011: `.ics`: osobne wydarzenia zamiast `RRULE`, osobny token subskrypcji

**Kontekst.** Reguły, odwołania i przeniesienia trudno wyrazić przez `RRULE`/`EXDATE`/`RDATE`, a obsługa wyjątków różni się między aplikacjami kalendarza.

**Decyzja.** Każdy termin to osobny `VEVENT` ze stabilnym `UID`. Subskrypcja przez osobny token tylko do odczytu.

**Konsekwencje.** Większy plik (setki wydarzeń na semestr, akceptowalne). Spójne działanie we wszystkich klientach.

---

## ADR-012: Wynik parsera przechowywany jako `jsonb`, bez tabeli zajęć

**Kontekst.** Bez wyszukiwania po nauczycielach i salach (ADR-009, ADR-010) nie potrzebujemy zapytań SQL przez wszystkie plany.

**Decyzja.** Zostaje kolumna `data jsonb`. `class_key` liczony w pamięci. Plan ma kilkaset pozycji, filtrowanie w pamięci jest tanie.

**Rewizja**, jeśli: pojawi się potrzeba zapytań przekrojowych albo pomiary pokażą problem z NFR-PERF.

---

## ADR-013: Czas lokalny Europe/Warsaw dla zajęć

**Decyzja.** Daty i godziny zajęć oraz wpisów jako `date` + `time` (czas lokalny). `timestamptz` tylko dla znaczników technicznych.

**Uzasadnienie.** Zajęcia o 8:30 odbywają się o 8:30 niezależnie od zmiany czasu. Zapis w UTC przesuwałby je o godzinę po zmianie czasu.

---

## ADR-014: Źródłem planów pozostaje PDF, nie rozkład spersonalizowany degry

**Kontekst.** Degra ma „Rozkład spersonalizowany” (`page=student`): formularz GET (kierunek, semestr, numery grup)
zwracający listę tekstową zajęć, np. „godz. 9:15-10:00 ćwiczenia z Logika dla informatyków, prowadzący Julia Kużelewska
w sali C22, grupa nr 1”. Taki format łatwiej odczytać maszynowo niż PDF.

**Decyzja.** Głównym źródłem pozostaje PDF. Rozkład spersonalizowany służy do kontroli poprawności parsera (T1.10).

**Uzasadnienie.** Lista tekstowa nie zawiera:
- oznaczeń tygodni I/II (trójkątne pola są tylko w PDF-ie), a od nich zależą daty w kalendarzu;
- struktury grup (które Ps należą do której Ćw) ani listy istniejących grup: użytkownik musiałby znać numery;
- skrótów przedmiotów.

Do tego jedno zapytanie zwraca plan jednego zestawu grup, a PDF to cały kierunek i semestr w jednym pliku.

**Konsekwencje.** Parser PDF jest dalej kluczowym komponentem. Porównanie z listą tekstową w testach i przy
synchronizacji wykrywa błędy parsowania, których nie widać w samym PDF-ie.

---

## ADR-015: Hosting: Cloudflare (frontend, proxy, TLS) + maszyna wirtualna Oracle Cloud (API, baza)

**Kontekst.** Projekt portfolio, bez budżetu. Ciasteczko sesji wymaga, żeby frontend i API były pod jedną domeną (ADR-007).

**Decyzja.** Frontend na Cloudflare Pages; `/api/*` i `/cal/*` przekazywane przez Pages Function do API na VM
Oracle Cloud (istniejąca, współdzielona z inną aplikacją; docelowo możliwa przeprowadzka) przez Cloudflare Tunnel. Źródło chronione przez Cloudflare Access. Kopie w Cloudflare R2.
Szczegóły w [04-architektura.md](04-architektura.md) §4.6.

**Konsekwencje.**
- Koszt: tylko domena.
- Brak otwartych portów na VM; TLS, CDN i ochrona przed prostymi atakami po stronie Cloudflare.
- Podglądy frontendu dla każdego PR (Pages).
- Obrazy Dockera muszą być budowane dla `arm64`.
- Ryzyko odebrania darmowej maszyny przez Oracle (R-12): wymaga skryptu odtworzenia i kopii poza Oracle.

**Odrzucone.** Frontend i API na dwóch różnych domenach (ciasteczka trzeciej strony, CORS, ograniczenia Safari);
wszystko na VM bez Pages (brak podglądów PR, więcej obciążenia VM); płatny VPS (zbędny koszt na tym etapie).

---

## ADR-016: Konwencja językowa

**Decyzja.** Repozytorium po angielsku: kod, komentarze, komunikaty logów, nazwy tabel i kolumn, README, commity, PR-y.
Dokumentacja projektowa w `docs/` po polsku (łatwiejsza do dyskusji, projekt dotyczy polskiej uczelni).
Interfejs użytkownika po polsku.

**Konsekwencje.** Istniejące polskie komentarze i komunikaty trzeba przetłumaczyć (T0.4). Pojęcia domenowe
w kodzie mają stałe angielskie odpowiedniki: termin = `Occurrence`,
zajęcia = `ClassEntry`, typ tygodnia = `WeekType`, reguła serii = `SeriesRule`, wpis = `Note`.
