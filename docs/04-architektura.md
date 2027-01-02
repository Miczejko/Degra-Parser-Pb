# 4. Architektura

## 4.1 Stan obecny (grudzień 2026)

| Komponent | Technologia | Stan |
|---|---|---|
| `parser/degra.parser` | .NET 10, PdfPig | Parsuje PDF do `Schedule` (`TimeSlots`, `Groups`, `Entries`, `Warnings`). Test inwariantów na 4 PDF-ach w `testData/` |
| `parser/.../cli` | .NET 10 | Narzędzie wiersza poleceń do ręcznego parsowania |
| `degra-parser-api` | ASP.NET Core 10, EF Core, Npgsql | `SourceDiscoveryService` (co 6 h) czyta listę planów z degry (`page=st`) i zapisuje źródła wybranych kierunków w `schedules`; `ScheduleSyncService` (co 15 min) pobiera PDF każdego aktywnego źródła, porównuje hash, parsuje i zapisuje wynik w tym wierszu (kolumna `jsonb`). `SchedulesController`: `GET /api/schedules` (lista bez danych planu), `/{id}`. `/health/db` |
| `api.IntegrationTests` | xUnit, Testcontainers (PostgreSQL), WebApplicationFactory | Testy bazy, zachowania encji, synchronizacji (fałszywy HTTP i `TimeProvider`) i kontrolera |
| `degra-parser-web` | Angular 22, signals, `httpResource`, Vitest, ESLint | Lista planów i widok planu pogrupowany po dniach (tabela) |
| CI | GitHub Actions | `ci-backend.yml` i `ci-frontend.yml`, uruchamiane dla `main` i `develop` |
| Infrastruktura | Docker Compose | PostgreSQL 17 + API; migracje stosowane ręcznie |

### Dług techniczny do usunięcia przy okazji prac

| Problem | Gdzie | Zadanie |
|---|---|---|
| ~~Lista PDF-ów wpisana ręcznie, interwał 1 min~~ | `appsettings.json` | T1.6 (zrobione: źródła z listy planów na degrze, `ScheduleSync:Programs`, interwał 15 min) |
| ~~Dzień tygodnia jako polski napis, porównywanie napisów we froncie~~ | `Models.cs`, `schedule-detail.ts` | T1.2 (zrobione: `DayOfWeek` zapisany jako `"Monday"`, polskie nazwy tylko w UI) |
| ~~Brak stabilnego identyfikatora zajęć~~ | `ClassEntry` | T1.4 (zrobione: `Domain/ClassKey`, liczony w pamięci, §4.4 A) |
| ~~`UpdatedAt` oznacza czas synchronizacji, nie publikacji planu na degrze~~ | `Schedule` (API) | T1.7 (zrobione: `SyncedAt`, `CheckedAt` i `LastError`) |
| Model frontendu nie ma `groups` i `timeSlots` | `models.ts` | T2.1 |
| ~~`GET /api/schedules` zwraca wszystkie pełne plany (duża odpowiedź, nieużywane przez front)~~ | `SchedulesController` | T1.7 (zrobione: zwraca lekką listę, zastąpił `/lite`) |
| Kontener API uruchamiany z `ASPNETCORE_ENVIRONMENT: Development` | `docker-compose.yml` | T3.4 |
| `UseHttpsRedirection` zbędne za Cloudflare (TLS kończy się na proxy) | `Program.cs` | T3.4 |
| CI nie uruchamia się dla branchy funkcjonalnych | workflows | T0.2 |
| Biblioteka parsera pisze na konsolę (`Console.WriteLine`) | `PlanParser.cs` | T0.4 (usunąć albo `ILogger`) |
| Komentarze i komunikaty po polsku (konwencja: angielski, NFR-MAINT-07) | parser, `docker-compose.yml`, workflow CI, `models.ts` | T0.4 |

## 4.2 Architektura docelowa

Struktura repozytorium pozostaje bez zmian (parser, API, web). Wewnątrz API wydzielamy warstwy:

```
degra-parser-api/
  degra-parser-api/
    Domain/          czysta logika bez EF, HTTP i dysku: ClassKey, OccurrenceGenerator, ScheduleMatcher,
                     NoteRelocator, TeacherNameMatcher, IcsWriter
      Calendar/      AcademicCalendar, CalendarValidator, CalendarFile (format pliku kalendarza)
    Data/            AppDbContext, konfiguracja encji
    Models/          encje EF
    Services/        BackgroundService: ScheduleSyncService, SourceDiscoveryService,
                     TeacherSyncService, CleanupService; serwisy aplikacyjne;
                     kalendarz: CalendarFileReader (dysk + JSON), CalendarSeeder, CalendarSeedService (seed przy starcie)
    Auth/            uwierzytelnianie ciasteczkiem, sekrety, rate limiting
    Controllers/     REST API
    Calendar/        pliki JSON kalendarza akademickiego (np. 2026-zima.json)
  api.UnitTests/     NOWY: testy jednostkowe Domain/, bez Dockera
  api.IntegrationTests/  testy integracyjne (Testcontainers)
```

Projekt `api.UnitTests` jest osobny, bo testy jednostkowe mają działać szybko i bez Dockera
(lokalnie przy każdej zmianie), a integracyjne są w `api.IntegrationTests`.

### Komponenty i przepływy

1. **SourceDiscoveryService** (co 6 h): pobiera listę planów studiów stacjonarnych z degry (`page=st`),
   aktualizuje tabelę źródeł (URL, kierunek, semestr). Źródła, które zniknęły, oznacza jako nieaktywne.
   Szczegóły poniżej („Wykrywanie źródeł”).
2. **ScheduleSyncService** (co 15 min): dla każdego aktywnego źródła pobiera PDF → hash → przy zmianie:
   parsuje → walidacja (FR-SYN-03) → dopasowanie stary ↔ nowy (`ScheduleMatcher`) → w jednej transakcji:
   zapis nowej wersji, zapis historii zmian, przeniesienie wpisów użytkowników (`NoteRelocator`).
3. **TeacherSyncService** (raz na dobę, w nocy): lista nauczycieli z `page=nau` (`<option value=ID>`),
   dla każdego strona planu: zajęcia i konsultacje z listy „Szczegółowy rozkład zajęć” / atrybutów `data-content`.
4. **CleanupService** (raz na dobę): trwałe usuwanie wpisów po karencji, wygasłych kodów parowania,
   kont nieaktywnych 13 miesięcy.
5. **API**: odczyt planów, kalendarza i terminów; konto; wpisy i reguły; eksport `.ics`.
6. **Frontend**: Angular; komunikacja wyłącznie z API pod tą samą domeną (`/api`, `/cal`).

### Walidacja nowej wersji planu (T1.8)

Nowa wersja jest odrzucana (`Domain/ScheduleValidator`, FR-SYN-03), gdy parser rzucił wyjątek, nie ma w niej zajęć
albo brakuje w niej > 30% unikalnych kluczy (`ClassKey`) zapisanej wersji. Zmiana samej godziny, sali lub prowadzącego
nie jest brakiem. Od T4.2 próg będzie liczony z wyniku `ScheduleMatcher`.

- **Odrzucenie**: powód w `last_error` i ostrzeżenie w logach; `data`, `content_hash`, `synced_at` i `checked_at` bez
  zmian, więc API podaje ostatnią dobrą wersję, a następna runda próbuje ponownie.
- **Nowy semestr**: jeśli od `synced_at` zaczął się semestr z tabeli `semesters` (data w Warszawie), pierwsza zmiana
  planu nie jest porównywana ze starą wersją. Plan opublikowany przed tą datą czeka na nią jako odrzucony, a potem
  wchodzi sam. Wymaga kalendarza nowego semestru w `Calendar/`.
- **Ręczne przyjęcie**: pusty `content_hash` też wyłącza porównanie:
  `UPDATE schedules SET "ContentHash" = '' WHERE "Id" = '…';`. Tak samo działają migracje wymuszające ponowne
  parsowanie, więc poprawka parsera, która zmienia klucze, nie jest odrzucana.

### Stan synchronizacji (T1.9)

`GET /health/sync` (publiczny): `status`, `lastSuccessAt`, `activeSources`, `sourcesWithError`, `warnings`.
Liczone z aktywnych wierszy `schedules`, bez osobnej tabeli: ostatni sukces to najnowsze `checked_at`, źródło z błędem
ma `last_error` (także wersja odrzucona w walidacji). Treść błędów jest tylko w bazie i logach.

| `status` | Kiedy | HTTP |
|---|---|---|
| `Healthy` | wszystko działa | 200 |
| `Degraded` | synchronizacja działa, ale źródło ma błąd albo jest ostrzeżenie | 200 |
| `Unhealthy` | ostatni sukces > 2 h temu albo nie było żadnego | 503 |

Jeden zepsuty plan nie daje 503, bo to problem z PDF-em, a nie z serwerem. Monitor (T3.7), który ma zgłaszać też
`Degraded`, musi sprawdzać treść odpowiedzi, nie tylko kod. Ostrzeżenie o kalendarzu (FR-CAL-08) pojawia się 7 dni przed
końcem ostatniego semestru w bazie i zostaje do dodania następnego.

### Wykrywanie źródeł (T1.6)

- **Parser strony** (`Domain/DiscoverUrls.ParsePdfUrls`, bez HTTP): strona `page=st` to ciąg `<h2>` z kierunkiem
  („Studia stacjonarne, kierunek *informatyka*”), `<h3>` ze stopniem („Studia I stopnia …”) i linków `<a>` do PDF-ów.
  Kod kierunku = prefiks kierunku + stopień: `informatyka` → `INF`, `informatyka i ekonometria` → `IE`,
  `matematyka stosowana` → `MS`, `data science` → `DS`, `cyberbezpieczeństwo` → `CYB`, więc np. `INF1`, `MS2`.
  Semestr z tekstu linku („Semestr V” = 5), etykieta bez daty aktualizacji. Pomijane: komentarze HTML, sekcje inne
  niż „Studia …, kierunek …” (informacje ogólne, Erasmus) i linki bez „Semestr” (szkolenia biblioteczne).
  Nieznany kierunek lub stopień → ostrzeżenie w logach. Zapisana strona: `testData/degra-html/rozklad-st.html`.
- **Kierunki**: synchronizowane są tylko kody z `ScheduleSync:Programs` (domyślnie `INF1`, `INF2`).
- **Zapis**: wiersze `schedules` są dopasowywane po ścieżce URL-a bez query, bo `?id=` na degrze zmienia się także
  wtedy, gdy PDF się nie zmienił (sprawdzone na żywo: nowe id przy kolejnym wyświetleniu listy, a stary adres zwraca
  ten sam plik). Zmienia się wtedy tylko `source_url` w tym samym wierszu, a synchronizacja po hashu decyduje,
  czy parsować ponownie. Nowy PDF dostaje wiersz bez `data`; plan, którego nie ma na stronie, dostaje
  `is_active = false`, a gdy wróci, znowu `true`. Nieaktywne źródła nie są pobierane.
- **Strona nieczytelna** (błąd HTTP, brak jakiegokolwiek planu na stronie, błąd bazy): nic się nie zmienia, zostają
  ostatnie dane, a w logach jest błąd lub ostrzeżenie (NFR-EXT-03).
- **Degra**: żądania po kolei, nigdy równolegle; każde z User-Agentem `ScheduleSync:UserAgent`
  (domyślnie `PlanPB/1.0 (+https://github.com/Miczejko/Degra-Parser-Pb)`, NFR-EXT-02). Wszystkie opcje
  są walidowane przy starcie (`ValidateOnStart`).
- **API**: `GET /api/schedules` i `/{id}` pomijają źródła, których PDF nie został jeszcze pobrany.
- **Kolejność przy starcie**: serwisy działają równolegle, więc pierwsza runda synchronizacji czeka na koniec
  pierwszej rundy wykrywania (`SourceDiscoveryGate`, najdłużej 5 min), żeby nowe plany nie czekały 15 min.

## 4.3 Model danych (docelowy)

Typy: `date`/`time` dla czasu lokalnego zajęć, `timestamptz` (UTC) dla znaczników technicznych.

### Plany

```
schedules                        -- istniejąca tabela, rozszerzona
  id                uuid PK
  source_url        text UNIQUE
  title             text
  study_mode        text         -- 'stacjonarne'
  program           text         -- kod kierunku jak w ScheduleSync:Programs, np. 'INF1'
  semester_no       int          -- w kodzie SemesterNumber
  is_active         bool         -- false, gdy plan zniknął z degry
  content_hash      text         -- pusty do pierwszej synchronizacji
  data              jsonb NULL   -- surowy wynik parsera (degra.parser.Schedule); NULL, dopóki PDF nie został pobrany
  synced_at         timestamptz NULL  -- ostatnia zmiana treści; NULL do pierwszej synchronizacji
  checked_at        timestamptz NULL  -- ostatnie udane sprawdzenie (także bez zmian); błąd go nie zmienia
  last_error        text NULL    -- ostatni błąd pobrania/parsowania/walidacji; udana próba go czyści; nie jest w API

schedule_changes
  id                uuid PK
  schedule_id       uuid FK → schedules
  detected_at       timestamptz
  class_key         text
  kind              text         -- moved | added | removed
  old_slot          jsonb NULL   -- {day, start, end, room, teacher}
  new_slot          jsonb NULL
  INDEX (schedule_id, detected_at)
```

Zajęcia nie są spłaszczane do osobnej tabeli (decyzja ADR-012): plan ma kilkaset pozycji, filtrowanie
w pamięci jest tanie, a `class_key` jest liczony deterministycznie z danych w `data`.

### Kalendarz akademicki

```
semesters
  id                text PK      -- np. '2026-zima'
  starts_on         date
  ends_on           date

academic_days                    -- jeden wiersz na każdy dzień semestru
  date              date PK
  semester_id       text FK → semesters
  kind              text         -- Classes | Free (nazwy enuma `DayKind`)
  week_type         text NULL    -- I | II | Both (I/II; enum `WeekType`); NULL dla dni wolnych (w tym tygodni X)
  label             text NULL    -- np. 'Święto Niepodległości', 'Przerwa świąteczna'
```

Plik źródłowy powstaje z obrazka kalendarza na stronie głównej degry (`rozklad.php?page=st`; tabela tygodni:
wiersze to dni tygodnia, kolumny to tygodnie, dni wolne na czerwono, pod spodem typ tygodnia I / II / I/II / X).
Format pliku odpowiada obrazkowi, żeby przepisywanie było proste:

```json
{
  "id": "2026-zima",
  "startsOn": "2026-10-01",
  "endsOn": "2027-02-03",
  "weeks": [
    { "from": "2026-10-01", "type": "I" },
    { "from": "2026-10-05", "type": "II" },
    { "from": "2026-10-12", "type": "I" },
    { "from": "2026-10-19", "type": "II" },
    { "from": "2026-10-26", "type": "I" },
    { "from": "2026-11-02", "type": "II" },
    { "from": "2026-11-09", "type": "I" },
    { "from": "2026-11-16", "type": "II" },
    { "from": "2026-11-23", "type": "I" },
    { "from": "2026-11-30", "type": "II" },
    { "from": "2026-12-07", "type": "I" },
    { "from": "2026-12-14", "type": "II" },
    { "from": "2026-12-21", "type": "I" },
    { "from": "2026-12-28", "type": "X" },
    { "from": "2027-01-04", "type": "X" },
    { "from": "2027-01-11", "type": "II" },
    { "from": "2027-01-18", "type": "I" },
    { "from": "2027-01-25", "type": "I/II" },
    { "from": "2027-02-01", "type": "I" }
  ],
  "freeDays": [
    { "from": "2026-11-09", "to": "2026-11-10", "label": "Dni wolne od zajęć" },
    { "from": "2026-11-11", "to": "2026-11-11", "label": "Święto Niepodległości" },
    { "from": "2026-12-24", "to": "2027-01-08", "label": "Przerwa świąteczna" }
  ]
}
```

(Kalendarz semestru zimowego 2026/27 odczytany z obrazka `parser/degra.parser/testData/calendar/2026-zima.png`,
plik `degra-parser-api/degra-parser-api/Calendar/2026-zima.json`. Tygodnie X są pomijane w naprzemienności, a po
tygodniu I/II znów jest I, więc typu nie da się pewnie wyliczać wzorem.)

**Plik.** Jeden plik na semestr w `Calendar/` projektu API; nazwa pliku (bez `.json`) = `id` semestru. Pliki są
kopiowane do katalogu wyjściowego i do obrazu Dockera. Każdy tydzień trwa od podanej daty do dnia przed kolejnym
wpisem, ostatni do `endsOn`. Zakres `freeDays` obejmuje oba końce (`to` włącznie); `label` jest opcjonalny.

**Walidacja** (`CalendarValidator`; test w CI sprawdza każdy plik w `Calendar/`):
- `id` niepusty, `startsOn` ≤ `endsOn`, co najmniej jeden tydzień;
- pierwszy tydzień zaczyna się w `startsOn` (może to być środek tygodnia, np. czwartek 1.10);
- każdy kolejny tydzień zaczyna się w poniedziałek dokładnie 7 dni po poniedziałku poprzedniego (wykrywa brakujący
  tydzień, duplikat, złą kolejność i zły dzień);
- typ tygodnia ∈ {`I`, `II`, `I/II`, `X`}; żaden tydzień nie zaczyna się po `endsOn`;
- `freeDays`: `from` ≤ `to`, w zakresie semestru, zakresy nie nakładają się na siebie (nakładanie z tygodniami,
  także X, jest dozwolone);
- nieznane pole w JSON-ie jest błędem (literówka nie przechodzi po cichu);
- między plikami: `id` się nie powtarza, a zakresy dat semestrów się nie nakładają (dzień należy do jednego semestru:
  `date` jest kluczem `academic_days`).

**Rozwinięcie w dni** (`AcademicCalendar`): dla każdego dnia od `startsOn` do `endsOn`: tydzień X → `Free`;
dzień w `freeDays` → `Free` z etykietą zakresu (także wewnątrz tygodnia X); pozostałe → `Classes` z typem tygodnia
(`I/II` → `Both`: odbywają się zajęcia obu typów tygodni, Q-14). Weekendy podlegają tym samym regułom (dla studiów
stacjonarnych nie mają znaczenia).

**Seed** (`CalendarSeedService` przy starcie aplikacji, przed synchronizacją planów; `CalendarSeeder` dla jednego
semestru): w jednej transakcji upsert wiersza `semesters`, usunięcie dni tego semestru (oraz dni z jego zakresu dat,
np. po zmianie `id`) i wstawienie dni na nowo. Idempotentny: kolejny start z tym samym plikiem daje ten sam stan,
poprawiony plik nadpisuje dni, skrócony semestr traci nadmiarowe dni. Błędny plik zatrzymuje start aplikacji. Brak
tabel (migracje nie zostały zastosowane) albo niedostępna baza jest logowany jako błąd, a API startuje; seed powtórzy
się przy następnym starcie.

**API** (`GET /api/semesters/current`): semestr, który zawiera dzisiejszą datę w strefie Europe/Warsaw (ADR-013), ze
wszystkimi dniami posortowanymi po dacie (`kind`, `weekType`, `label` jak w bazie); między semestrami 404.
Dni wolne można porównać z harmonogramem roku akademickiego (zarządzenie rektora, PDF na `pb.edu.pl`).
Zamiany dni („wg rozkładu na piątek”, np. 17.06 i 23.06.2027) są poza zakresem (Q-14): w te dni aplikacja pokazuje
zwykły plan danego dnia tygodnia.

### Nauczyciele

```
teachers
  id                int PK       -- ID z degry
  display_name      text         -- 'Adamski Marcin'
  surname           text
  first_name        text
  title             text NULL    -- 'dr inż.'
  synced_at         timestamptz

teacher_consultations
  id                uuid PK
  teacher_id        int FK → teachers
  weekday           int
  starts_at         time
  ends_at           time
  room              text NULL
```

### Konta i sekrety

```
users
  id                uuid PK
  created_at        timestamptz
  last_seen_at      timestamptz
  recovery_saved    bool         -- użytkownik potwierdził zapisanie kodu
  preferences       jsonb        -- {scheduleId, groups[], hiddenSubjects[], icsShowCancelled}
  changes_seen_at   timestamptz  -- do FR-CHG-03

user_secrets
  id                uuid PK
  user_id           uuid FK → users ON DELETE CASCADE
  kind              text         -- session | recovery | pairing | calendar
  hash              bytea UNIQUE -- SHA-256 sekretu
  label             text NULL    -- dla sesji: 'Safari, iOS'
  created_at        timestamptz
  last_used_at      timestamptz NULL
  expires_at        timestamptz NULL   -- pairing: +10 min
  INDEX (user_id, kind)
```

Ograniczenia: najwyżej jeden aktywny `recovery` i jeden `calendar` na użytkownika (wymiana = usunięcie starego
i dodanie nowego w transakcji).

### Wpisy i reguły

```
notes
  id                uuid PK
  user_id           uuid FK → users ON DELETE CASCADE
  schedule_id       uuid FK → schedules
  class_key         text NULL    -- NULL = wpis do samego dnia (FR-NOTE-03)
  date              date
  starts_at         time NULL    -- termin zajęć, do którego przypięty jest wpis
  week_pattern      text NULL    -- pozycja w szablonie (rozróżnia zajęcia naprzemienne)
  kind              text         -- note | exam | cancelled | moved
  text              text NULL    -- maks. 1000 znaków
  moved_to_date     date NULL    -- tylko dla kind = moved
  moved_to_start    time NULL
  moved_to_end      time NULL
  moved_to_room     text NULL
  status            text         -- ok | needs_review
  created_at, updated_at   timestamptz
  deleted_at        timestamptz NULL   -- miękkie usunięcie (karencja)
  INDEX (user_id, schedule_id, date)
  INDEX (schedule_id, class_key) WHERE deleted_at IS NULL

series_rules  -- odnosi się do jednej pozycji w szablonie: (class_key, starts_at, week_pattern)
  id                uuid PK
  user_id           uuid FK → users ON DELETE CASCADE
  schedule_id       uuid FK → schedules
  class_key         text
  starts_at         time         -- które wystąpienie w tygodniu
  week_pattern      text         -- Every | WeekI | WeekII: pozycja w szablonie, której dotyczy reguła
  pattern           text         -- every | week1 | week2 | dates
  valid_from        date NULL
  valid_to          date NULL
  dates             date[] NULL  -- dla pattern = dates
  created_at, updated_at   timestamptz
  deleted_at        timestamptz NULL
  UNIQUE (user_id, schedule_id, class_key, starts_at, week_pattern) WHERE deleted_at IS NULL
```

## 4.4 Kluczowe algorytmy

Wszystkie w `Domain/`, jako czyste funkcje z testami jednostkowymi.

### A. Klucz zajęć (`ClassKey`)

```
class_key = hex(SHA-256(UTF-8(normalize(subject) + "|" + normalize(type) + "|" + normalize(group))))[..16]
normalize(s) = null → ""; Unicode NFC; każdy ciąg białych znaków → jedna spacja; trim; ToUpperInvariant
```

- Wynik: pierwsze 16 znaków zapisu szesnastkowego, małymi literami (64 bity), np. `c6d31d13b5c83329`.
- NFC, bo tekst z PDF-a może zawierać literę rozłożoną na znak bazowy i znak łączący (`e` + ogonek zamiast `ę`).
- Białe znaki to także tabulator i twarda spacja (`\u00A0`), częste w tekście wyciągniętym z PDF-a.
- Brak grupy (`null`) daje ten sam klucz co pusta grupa i inny niż grupa „Wszyscy”.
- Separator `|` oddziela pola, żeby `("A B", "C")` i `("A", "B C")` miały różne klucze.

Bez dnia, godziny, sali i prowadzącego, bo te mogą się zmieniać przy tych samych zajęciach.
Pozycje równoległe bez nazwy grupy (np. lektoraty i WF: kilka pozycji o tej samej godzinie, różniących się
tylko prowadzącym i salą) mają ten sam klucz, dzień i godzinę. Ich rozróżnienie jest poza kluczem
(do ustalenia przed T2.4 i T4.1).
**Uwaga:** zmiana funkcji `normalize` zmienia wszystkie klucze. Taka zmiana wymaga migracji danych
(przeliczenia `class_key` w `notes`, `series_rules`, `schedule_changes`). Funkcja jest pokryta testem
z ustalonymi wartościami, żeby zmiana nie przeszła niezauważona.

### B. Dopasowanie wersji planu (`ScheduleMatcher`)

Wejście: zajęcia starej i nowej wersji. Wyjście: lista par i klasyfikacja.

1. Grupowanie po `class_key`.
2. W każdej grupie: pary z identyczną pozycją (dzień + start + wzorzec tygodni) → `unchanged` (zmiana sali lub prowadzącego
   jest odnotowywana w szczegółach, ale termin się nie zmienia).
3. Pozostałe w grupie: parowanie zachłanne po koszcie: ten sam dzień przed innym dniem, potem najmniejsza
   różnica godziny rozpoczęcia, potem zgodny wzorzec tygodni, przy remisie kolejność w tygodniu. Pary → `moved`.
4. Stare bez pary → `removed`; nowe bez pary → `added`.
5. Walidacja: jeśli `removed` > 30% starych zajęć → wersja odrzucona (FR-SYN-03).

Wynik musi być deterministyczny (ta sama para wejść → ten sam wynik).

### C. Przeniesienie wpisów (`NoteRelocator`)

Dla każdej pary `moved` (stary dzień i start → nowy dzień i start) i każdego wpisu z
`class_key` = klucz, `starts_at` = stary start, `weekday(date)` = stary dzień, `date >= dziś`:

1. Nowa data = data w tym samym tygodniu ISO, przypadająca na nowy dzień; nowy `starts_at`.
2. Jeśli nowa data nie jest dniem zajęć (dzień wolny, poza semestrem, wykluczona przez typ tygodnia lub regułę),
   wpis zostaje na nowej dacie ze statusem `needs_review`.
3. Każda zmiana trafia do komunikatu dla użytkownika (FR-NOTE-08).

Dla `removed`: `deleted_at = now()` dla wpisów i reguł danego klucza. Dla `added` z kluczem, który ma
wpisy oznaczone jako usunięte w karencji: przywrócenie (`deleted_at = NULL`) i próba dopasowania terminu jak wyżej.

Reguły typu `dates` są przesuwane tak samo (każda data osobno). Reguły `every/week1/week2` pozostają bez zmian,
aktualizowany jest tylko `starts_at`.

### D. Generowanie terminów (`OccurrenceGenerator`)

Wejście: zajęcia planu po filtrze grup, dni kalendarza akademickiego w zakresie, reguły i wpisy użytkownika (opcjonalnie).

```
dla każdego dnia d w zakresie:
  jeśli d.kind = Free → pomiń (dzień oznaczony w UI)
  weekday = isoWeekday(d.date)
  dla każdych zajęć z (day = weekday):
     reguła = reguła użytkownika dla pozycji (class_key, start, week_pattern), jeśli istnieje
     jeśli reguła:   odbywa się = pasuje(reguła, d)          → pewny
     w przeciwnym razie:
        Every       → odbywa się                                       → pewny
        WeekI       → odbywa się, gdy d.week_type ∈ {I, Both}          → niepewny
        WeekII      → odbywa się, gdy d.week_type ∈ {II, Both}         → niepewny
     jeśli odbywa się: termin(class_key, d.date, start)
zastosuj wpisy: cancelled → status odwołany; moved → przenieś termin (zachowując pierwotny jako odniesienie);
                pozostałe wpisy dołącz do terminu
```

Pierwszeństwo: wpis dla terminu > reguła serii > wzorzec z PDF-a (FR-RULE-03).

**Zajęcia naprzemienne.** W PDF-ie ten sam przedmiot może mieć oba trójkąty w jednym bloku: w `isi5.pdf`
wykład „Systemy mobilne” (wtorek 14:00, B5) w tygodniu I prowadzi jedna osoba, w tygodniu II druga.
Obie pozycje mają ten sam `class_key` i godzinę, a różnią się wzorcem tygodni. Dlatego reguły są przypisane do
pozycji (z `week_pattern`), a nie do samego klucza. Wpisy wskazują termin przez (`class_key`, datę, godzinę).
W zwykłym tygodniu odbywa się tylko jedna z pozycji, więc termin jest jednoznaczny. W tygodniu I/II odbywają
się obie (Q-14), dlatego wpis zapisuje też `week_pattern` pozycji.

Pole z jednym trójkątem (drugi pusty) oznacza zajęcia tylko w jednym typie tygodnia, np. w `isi3.pdf` laboratoria MSC:
grupa L 9 w tygodniu I, L 10 w tygodniu II w tym samym terminie. Parser rozpoznaje to po położeniu trójkąta
(T1.3). Przypisanie trójkąta do tygodnia jest w konfiguracji (`ScheduleSync:TopLeftTriangleWeek`, nadpisania
`ScheduleSync:TriangleWeekOverrides` po początku nazwy pliku PDF, docelowo po kierunku z T1.6). Hash treści obejmuje
też to ustawienie, więc jego zmiana wymusza ponowne parsowanie.

### E. Dopasowanie nauczycieli (`TeacherNameMatcher`)

1. Z nazwy z PDF-a usuń tytuły (`prof.`, `dr hab.`, `dr inż.`, `mgr` itd.) i rozbij na człony.
2. Postać „A. Borowska” → (inicjał A, nazwisko Borowska); „Anna Borowska” → (Anna, Borowska).
3. Dopasuj do `teachers` po nazwisku (bez uwzględniania wielkości liter), potem po imieniu lub inicjale.
4. Dokładnie jeden kandydat → dopasowanie; zero lub kilku → brak (FR-TCH-05).

### F. Konto i sesja

- **Utworzenie** (`POST /api/account`): nowy `users` + sekret `session` (ciasteczko) + sekret `recovery`
  (zwracany w odpowiedzi jeden raz).
- **Uwierzytelnianie**: handler ciasteczka → SHA-256 tokenu → wyszukanie w `user_secrets` (kind = session) →
  `ClaimsPrincipal` z `user_id`. `last_used_at` i `users.last_seen_at` aktualizowane najwyżej raz na godzinę.
- **Odzyskanie** (`POST /api/account/recover`): hash kodu → znaleziony `recovery` → nowa sesja.
- **Parowanie**: zalogowane urządzenie tworzy sekret `pairing` (10 min). Nowe urządzenie
  `POST /api/account/pair` → sekret usunięty, nowa sesja.
- **Token kalendarza**: sekret `calendar`; `GET /cal/{token}.ics` szuka po hashu, nie wymaga ciasteczka.

### G. Generowanie `.ics` (`IcsWriter`)

- `VCALENDAR` z `VTIMEZONE` Europe/Warsaw, `X-WR-CALNAME`, `REFRESH-INTERVAL;VALUE=DURATION:PT6H`,
  `X-PUBLISHED-TTL:PT6H`.
- Każdy termin to osobny `VEVENT` (bez `RRULE`, ADR-011).
- `UID` = hash(schedule_id, class_key, pierwotna data, pierwotny start) + `@planpb`; przeniesienie
  przez użytkownika zmienia `DTSTART`, ale nie `UID`.
- `SUMMARY` = skrót przedmiotu + typ; `LOCATION` = sala; `DESCRIPTION` = pełna nazwa, prowadzący, grupa, notatki.
- Escapowanie zgodne z RFC 5545 (przecinki, średniki, nowe linie) i zawijanie linii do 75 oktetów.

## 4.5 API (docelowe)

Wszystkie odpowiedzi w JSON (camelCase), błędy jako `ProblemDetails`.

### Publiczne (bez konta)

| Metoda i ścieżka | Opis |
|---|---|
| `GET /api/schedules` | Lista planów bez danych (istnieje): kierunek, semestr, tryb, `isActive`, `syncedAt`, `checkedAt`; najpierw aktywne, potem od ostatnio zmienionych |
| `GET /api/schedules/{id}` | Plan ze szczegółami (istnieje) |
| `GET /api/schedules/{id}/changes?since=` | Historia zmian planu |
| `GET /api/semesters/current` | Bieżący semestr z dniami (istnieje, T1.5); 404 między semestrami |
| `GET /api/occurrences?scheduleId&groups&from&to` | Terminy w zakresie dat; z ciasteczkiem uwzględnia reguły i wpisy użytkownika |
| `GET /api/export.ics?scheduleId&groups&weeks` | Jednorazowy eksport (z ciasteczkiem: z korektami) |
| `GET /api/teachers/{id}` | Nauczyciel z konsultacjami |
| `GET /cal/{token}.ics` | Subskrypcja kalendarza |
| `GET /health/db`, `GET /health/sync` | Stan |

### Konto (ciasteczko sesji, oprócz tworzenia, odzyskiwania i parowania)

| Metoda i ścieżka | Opis |
|---|---|
| `POST /api/account` | Utworzenie konta; ustawia ciasteczko, zwraca kod odzyskiwania |
| `GET /api/account` | Dane konta i preferencje |
| `PUT /api/account/preferences` | Zapis preferencji |
| `POST /api/account/recovery-code` | Nowy kod odzyskiwania (stary traci ważność) |
| `POST /api/account/recovery-code/confirm` | Potwierdzenie zapisania kodu |
| `POST /api/account/recover` | Odzyskanie kodem; ustawia ciasteczko |
| `POST /api/account/pairing` | Nowy kod parowania (zwraca kod, dane do QR, czas wygaśnięcia) |
| `POST /api/account/pair` | Zalogowanie kodem parowania; ustawia ciasteczko |
| `GET /api/account/sessions` | Lista urządzeń |
| `DELETE /api/account/sessions/{id}` | Wylogowanie urządzenia |
| `POST /api/account/logout` | Wylogowanie bieżącego urządzenia |
| `GET /api/account/export` | Eksport danych (JSON) |
| `DELETE /api/account` | Usunięcie konta |
| `POST /api/account/calendar-feed` | Nowy token subskrypcji, zwraca URL |
| `GET/POST/PUT/DELETE /api/notes` | Wpisy (filtrowanie po planie i zakresie dat) |
| `GET/POST/PUT/DELETE /api/series-rules` | Reguły serii |
| `GET /api/account/notifications` | Komunikaty o zmianach i przeniesionych wpisach od ostatniej wizyty |

## 4.6 Wdrożenie (docelowe)

Decyzja: ADR-015. Wszystko na darmowych pakietach; jedyny koszt to domena.

```
przeglądarka ──HTTPS──▶ Cloudflare (DNS, TLS, CDN)  planpb.<domena>
                          │
                          ├─ /            → Cloudflare Pages (build Angulara)
                          └─ /api/*, /cal/* → Pages Function (proxy)
                                               │  + service token Cloudflare Access
                                               │  + nagłówek z IP klienta
                                               ▼
                         Cloudflare Tunnel ──▶ istniejąca VM Oracle Cloud (współdzielona z inną aplikacją)
                                               cloudflared → api (Docker) → db (PostgreSQL 17, Docker)
```

- **Jedna domena dla przeglądarki:** frontend i API są pod `planpb.<domena>`, bo Pages Function przekazuje
  `/api/*` i `/cal/*` do API. Ciasteczko sesji jest więc ciasteczkiem pierwszej strony (NFR-SEC-02, ADR-007),
  bez CORS.
- **Brak otwartych portów na VM:** `cloudflared` nawiązuje połączenie wychodzące. Nazwa hosta źródła
  (np. `origin.planpb.<domena>`) jest chroniona przez Cloudflare Access: przepuszcza tylko żądania z service tokenem
  dodawanym przez Pages Function. Firewall VM: tylko SSH (najlepiej też przez Tunnel albo z ograniczeniem IP).
- **IP klienta:** Pages Function przekazuje `CF-Connecting-IP` w nagłówku `X-Client-IP`. API ufa temu nagłówkowi,
  bo bezpośredni dostęp do źródła jest zablokowany (NFR-SEC-08).
- **Wspólna VM:** PlanPB działa obok istniejącej aplikacji, w osobnym projekcie Compose z limitami zasobów (T3.2, R-14).
  Przy wzroście ruchu przeniesienie na inny serwer tym samym skryptem.
- **Architektura:** obrazy Dockera wieloarchitekturowe (`amd64` + `arm64`), bo VM Ampere to ARM (kształt VM: Q-15),
  a lokalnie i przy ewentualnej przeprowadzce może to być x86.
- **Migracje:** EF Core migration bundle uruchamiany jako krok wdrożenia przed startem nowej wersji API.
- **Kopie zapasowe:** `pg_dump` z crona, szyfrowane, do Cloudflare R2 (darmowe 10 GB) (NFR-REL-04).
- **Wdrożenie frontendu:** Cloudflare Pages z integracją GitHub. Każdy PR dostaje podgląd pod osobnym adresem.
- **Wdrożenie API:** GitHub Actions po merge do `main` buduje obraz, publikuje go w GHCR i wdraża na VM
  (SSH przez Cloudflare Tunnel albo `docker compose pull` uruchamiany z workflow; szczegóły w T3.5).
- **Odtworzenie VM:** skrypt `deploy/setup-vm.sh` instaluje Docker, cloudflared i cron kopii (NFR-REL-07).
