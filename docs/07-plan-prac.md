# 7. Plan prac

## 7.1 Kamienie milowe

| Etap | Cel | Wydanie | Wartość dla użytkownika |
|---|---|---|---|
| **M0** | Przygotowanie | — | — |
| **M1** | Fundamenty danych | — | (wewnętrzne) poprawne, kompletne i opisane dane |
| **M2** | Plan spersonalizowany z datami | v0.2.0 | Mój plan z datami, „teraz / następne” |
| **M3** | Wdrożenie MVP | v0.3.0 | Aplikacja dostępna publicznie |
| **M4** | Zmiany w planie | v0.4.0 | „Co się zmieniło w planie” |
| **M5** | Konto anonimowe | v0.5.0 | Ustawienia na wielu urządzeniach (fundament pod M6–M7) |
| **M6** | Notatki i reguły serii | v0.6.0 | Notatki, odwołania, rzeczywisty rytm zajęć |
| **M7** | Kalendarz (`.ics`) | v0.7.0 | Plan z korektami w kalendarzu telefonu |
| **M8** | Nauczyciele i konsultacje | v0.8.0 | Konsultacje przy zajęciach, link do planu prowadzącego |
| **M9** | PWA i dopracowanie | v1.0.0 | Aplikacja na ekranie głównym, dopracowany UX |

Uzasadnienie kolejności:

- **M1 przed wszystkim:** każda funkcja korzysta z dat, klucza zajęć i kompletnej listy planów.
- **M3 wcześnie:** wdrożenie po pierwszej funkcji przydatnej użytkownikom. Wcześniejsze opinie, a problemy z infrastrukturą wychodzą przy małym zakresie.
- **M4 przed M6:** dopasowanie wersji planu (T4.1) jest warunkiem bezpiecznych notatek. Bez niego zmiana planu gubiłaby wpisy.
- **M8 na końcu zakresu podstawowego:** wartość dodatnia, ale niezależna od reszty. Można ją przesunąć wcześniej, jeśli M6 się opóźni.

Oznaczenia w zadaniach: **Wym.**: realizowane wymagania; **Zależy**: zadania, które muszą być skończone wcześniej;
**Testy**: wymagane testy (poziomy z [06-testy-i-jakosc.md](06-testy-i-jakosc.md)); **Gotowe, gdy**: kryterium ukończenia poza Definition of Done.

---

## M0: Przygotowanie

#### T0.1 Akceptacja dokumentacji i odpowiedzi na otwarte pytania
- Przegląd `docs/`, poprawki, odpowiedzi na pytania z [08-ryzyka-i-pytania.md](08-ryzyka-i-pytania.md) (otwarte: Q-11, Q-15, oba dopiero na M3; pozostałe mają odpowiedzi).
- **Gotowe, gdy:** dokumentacja ma status „zaakceptowana”, pytania blokujące M1 mają odpowiedzi.

#### T0.2 Rozszerzenie CI i nowy projekt testów jednostkowych
- Nowy projekt `degra-parser-api/api.UnitTests` (xUnit), dodany do `degra-parser.slnx`.
- Workflow: uruchamianie także dla pushy do `feature/**`; testy jednostkowe uruchamiane przed integracyjnymi.
- `.github/dependabot.yml` (NuGet, npm, github-actions, raz w tygodniu).
- **Testy:** przykładowy test w `api.UnitTests` przechodzi w CI.
- **Gotowe, gdy:** PR z brancha `feature/*` uruchamia oba workflow.

#### T0.3 Szablony i porządek w repozytorium
- `.github/pull_request_template.md` (opis, testy, wymagania, zrzuty ekranu), `CHANGELOG.md`.
- Opcjonalnie: zadania z tego planu jako GitHub Issues w GitHub Project (tablica: Do zrobienia / W toku / Gotowe).

#### T0.4 Konwencja językowa w istniejącym kodzie
- Tłumaczenie na angielski komentarzy i komunikatów: parser (`PlanParser*.cs`, `Models.cs`), `docker-compose.yml`,
  workflow CI, `models.ts`. Nazwy testów i README już są po angielsku.
- Usunięcie `Console.WriteLine` z biblioteki parsera: diagnostyka trafia do `Schedule.Warnings` albo do opcjonalnego
  `ILogger` przekazanego przez wywołującego (CLI może dalej wypisywać na konsolę).
- **Wym.:** NFR-MAINT-07, ADR-016. **Testy:** istniejące testy przechodzą bez zmian (zmiana bez wpływu na zachowanie).

---

## M1: Fundamenty danych

#### T1.1 Golden files parsera
- Zapis obecnego wyniku parsowania każdego PDF-a z `testData/` jako `testData/*.expected.json` (po ręcznej weryfikacji).
- Test porównujący wynik parsowania z plikiem; tryb aktualizacji (zmienna środowiskowa) do świadomej zmiany.
- **Wym.:** NFR-MAINT-03. **Testy:** parser.
- **Gotowe, gdy:** każda późniejsza zmiana parsera jest widoczna w diffie golden files.

#### T1.2 Dzień tygodnia jako enum
- `ClassEntry.Day` → `DayOfWeek` (lub własny enum ISO 1–7); serializacja JSON jako liczba albo stała nazwa angielska.
- Migracja danych w `schedules.data` (przeparsowanie: wyczyszczenie `content_hash` wymusi ponowne parsowanie przy synchronizacji).
- Frontend: usunięcie porównywania polskich napisów (`DAY_ORDER`), nazwy dni z mapy w UI.
- **Wym.:** FR-SYN-05. **Zależy:** T1.1. **Testy:** parser (golden files zaktualizowane), frontend (sortowanie dni).

#### T1.3 Wzorzec tygodni w parserze
- Parser już rozpoznaje trójkątne pola (`ClassifyShape`, `Block.IsSplit`) i zapisuje część bloku w `ClassEntry.Part`
  (1 = lewy górny trójkąt, 2 = prawy dolny).
- Zastąpienie `Part` polem `WeekPattern` (`Every | WeekI | WeekII`). Domyślnie lewy górny trójkąt = tydzień I.
- Opcja zmiany przypisania: `ParseOptions.TopLeftTriangleWeek` w parserze, w API konfiguracja globalna
  i nadpisanie dla kierunku (`ScheduleSync:TriangleWeekOverrides`).
- Obsługa przypadku, gdy wypełniony jest tylko jeden trójkąt (zajęcia tylko w jednym typie tygodnia, drugi pusty).
- Przykład w `testData/isi5.pdf` (INF1, semestr 5): wykład „Systemy mobilne”, wtorek 14:00, grupy W 1–3, oba trójkąty
  z różnymi prowadzącymi. Pojedyncze trójkąty: `isi5` (OWI, Graf.), `isi1` (MS), `isi3` (laboratoria MSC: dwie grupy
  na zmianę w tym samym terminie). `isi7` nie ma trójkątów.
- **Testy:** golden file `isi5`; test opcji odwrócenia przypisania; test, że pozycje naprzemienne mają ten sam `ClassKey`
  i różny `WeekPattern`.
- **Wym.:** FR-SYN-04. **Zależy:** T1.1. **Testy:** parser: PDF z oznaczeniami w `testData/` + golden file.

#### T1.4 Klucz zajęć (`ClassKey`)
- `Domain/ClassKey.cs`: normalizacja i hash (algorytm A).
- **Wym.:** podstawa FR-CHG, FR-NOTE. **Testy:** jednostkowe: różne zapisy tej samej nazwy → ten sam klucz;
  różny typ lub grupa → różny klucz; **test z ustalonymi wartościami** wykrywający zmianę funkcji.

#### T1.5 Kalendarz akademicki
- Encje `semesters`, `academic_days` + migracja.
- Format pliku `Calendar/<semestr>.json` (§4.3 w architekturze) + walidacja (daty w zakresie, każdy tydzień ma typ, brak nakładających się zakresów).
- Seed przy starcie (idempotentny upsert), domenowy `AcademicCalendar` (dzień → rodzaj, typ tygodnia).
- Przepisanie obrazka kalendarza bieżącego semestru (2026/27 zima) do pliku. Tydzień X = dni wolne; I/II = zajęcia obu typów tygodni (Q-14).
- `GET /api/semesters/current`.
- **Wym.:** FR-CAL-01..03, FR-CAL-05. **Testy:** jednostkowe (walidacja pliku, typy tygodni I/II/I-II/X);
  integracyjne (seed dwukrotnie = ten sam stan; endpoint).

#### T1.6 Automatyczne wykrywanie planów
- Zbadanie struktury `rozklad.php?page=st` (zapis HTML do `testData/degra-html/`).
- Parser HTML listy planów → (URL PDF, kierunek, semestr, rodzaj studiów).
- `SourceDiscoveryService` (co 6 h) aktualizuje źródła; `ScheduleSyncService` pobiera listę źródeł z bazy zamiast z `appsettings`.
- Kolumny `study_mode`, `program`, `semester_no`, `is_active` + migracja. Interwał synchronizacji domyślnie 15 min.
- Lista synchronizowanych kierunków w konfiguracji (`ScheduleSync:Programs`, kody jak na degrze). Na start `INF1` i `INF2`;
  później ewentualnie `IE1`, `MS1`, `MS2`, `DS1`, `CYB1` przez zmianę konfiguracji.
- Opcje typowane z walidacją (`ValidateOnStart`), User-Agent aplikacji.
- **Wym.:** FR-SYN-01, FR-SYN-07, NFR-EXT-01..03, NFR-MAINT-05. **Zależy:** —.
- **Testy:** jednostkowe parsera HTML (zapisany plik); integracyjne (nowe źródło dodane, zniknięte oznaczone jako nieaktywne, nieaktywne nie są pobierane).

#### T1.7 Porządki w tabeli i API planów
- `UpdatedAt` → `synced_at` (zmiana treści) + `checked_at` + `last_error`; migracja z zachowaniem danych.
- `GET /api/schedules` zwraca lekką listę z metadanymi z T1.6 (zamiast pełnych planów) i zastępuje `/lite`.
- **Testy:** integracyjne kontrolera i synchronizacji (zaktualizowane istniejące).

#### T1.8 Walidacja wyniku synchronizacji
- Odrzucenie wersji: wyjątek parsera, 0 zajęć, > 30% kluczy zajęć ze starej wersji nieobecnych w nowej.
- Reguła 30% nie dotyczy pierwszej zmiany po rozpoczęciu nowego semestru ani wierszy z pustym `content_hash`.
- Odrzucenie zapisuje `last_error`, loguje Warning, nie zmienia `data` ani `content_hash` (ponowna próba w następnej rundzie).
- **Wym.:** FR-SYN-03, NFR-REL-01, NFR-OBS-03. **Zależy:** T1.4, T1.7.
- **Testy:** integracyjne: każdy z trzech warunków odrzucenia; poprawna wersja po odrzuconej jest przyjmowana.

#### T1.9 Stan synchronizacji
- `GET /health/sync`: czas ostatniej udanej rundy, liczba źródeł z błędem; status błędu, gdy ostatnia udana runda > 2 h temu.
- Ostrzeżenie o brakującym kalendarzu następnego semestru (7 dni przed końcem obecnego).
- **Wym.:** FR-SYN-06, NFR-OBS-02, FR-CAL-08. **Testy:** integracyjne z `FakeTimeProvider`.

#### T1.10 Kontrola parsera rozkładem spersonalizowanym
- Parser listy tekstowej z `page=student` (format: „godz. 9:15-10:00 ćwiczenia z …, prowadzący … w sali …, grupa nr 1”).
- Test porównawczy: dla PDF-ów z `testData/` i zapisanych odpowiedzi `page=student` (w `testData/degra-html/`)
  zajęcia wybranego zestawu grup są takie same (przedmiot, typ, dzień, godziny, sala). Różnice = błąd parsera albo znana różnica formatu.
- Opcjonalnie później: ta sama kontrola przy synchronizacji dla jednego zestawu grup na plan, z ostrzeżeniem w logach.
- **Wym.:** ADR-014, NFR-MAINT-03. **Zależy:** T1.1, T1.2. **Testy:** jednostkowe parsera listy tekstowej + test porównawczy.

#### T1.11 Import kalendarza z obrazka
- Projekt CLI `tools/calendar-import` (.NET, ImageSharp): wejście = obrazek + data pierwszego dnia semestru,
  wyjście = `Calendar/<semestr>.json` w formacie z §4.3.
- Algorytm bez OCR: wykrycie siatki (linie tabeli) → kolumny = tygodnie, wiersze = dni tygodnia; data komórki wynika
  z pozycji i daty startu. Kolor komórki dnia: czerwony = wolny. Kolor dolnego wiersza: zielony = I, niebieski = II,
  różowy = X, pomarańczowy = I/II. Kolory jako konfigurowalna paleta z tolerancją.
- Nieznany kolor albo nieczytelna siatka → błąd z numerem kolumny i wiersza, a nie zgadywanie.
- Podgląd do porównania z obrazkiem: tabela tekstowa w CLI (FR-CAL-07), później strona `/kalendarz` we frontendzie.
- **Wym.:** FR-CAL-06, -07. **Zależy:** T1.5 (format pliku). **Testy:** jednostkowe na obrazku semestru 2026/27 zima
  (`parser/degra.parser/testData/calendar/2026-zima.png`): wynik równy ręcznie sprawdzonemu JSON-owi.

#### T1.13 Poprawki parsera z przeglądu golden files
Błędy znalezione przy ręcznej weryfikacji golden files (T1.1) w `isi3` i `isi5`, poprawiane razem:
- `Schedule.Title` i `UpdatedAt` czytane z PDF-a (dziś stałe `"test"` i `"0"` w `PlanParser.Parse`).
- Nałożone bloki w tej samej komórce (isi3, wtorek 17:40: język rosyjski pod hiszpańskim, identyczne prostokąty)
  → osobny wpis dla każdego bloku zamiast jednego sklejonego tekstu.
- Grupy wykładowe (isi5): `Ćw`/`Ps` dostają właściwego rodzica `W 1–3` według położenia kolumn (dziś zawsze `W 1`).
- Wychowanie fizyczne bez prowadzącego (isi3): godzina z treści („9:30 - 11:00”) nie trafia do `Teacher`;
  sprawdzenie `Start`/`End` względem tej godziny i powtórzonych wpisów.
- Zajęcia z prowadzącymi opisanymi pod planem (isi3, HES: „Opis poniżej”) → `Teacher` = `null` i oznaczenie
  „prowadzący w opisie planu” zamiast napisu jako nazwiska.
- Poza zakresem: seminaria w isi7 (`"Sem."` zamiast nazwy) – do poprawy przy planach z następnego semestru.
- **Wym.:** NFR-MAINT-03. **Zależy:** T1.1. **Testy:** parser: golden files `isi3`, `isi5` zaktualizowane
  (diff pokazuje tylko te poprawki) + testy jednostkowe dla nałożonych bloków i grup wykładowych.

---

## M2: Plan spersonalizowany z datami

#### T2.1 Modele i klient API we frontendzie
- Pełne typy (`groups`, `timeSlots`, metadane planu, semestr, terminy); serwis API dla nowych endpointów.
- **Testy:** frontend (serwis z `HttpTestingController`).

#### T2.2 Generator terminów (bez korekt użytkownika)
- `Domain/OccurrenceGenerator` wg algorytmu D: kalendarz + szablon + filtr grup (z hierarchią `GroupNode`).
- **Wym.:** FR-PLAN-02, FR-PLAN-10, ADR-001. **Zależy:** T1.2, T1.4, T1.5 (T1.3 opcjonalnie).
- **Testy:** jednostkowe: wszystkie przypadki z 6.1 pkt 4 dotyczące generatora; filtr grup (Ps → nadrzędne Ćw, „Wszyscy”).

#### T2.3 Endpoint terminów
- `GET /api/occurrences?scheduleId&groups&from&to` (limit zakresu: maks. 1 semestr).
- **Wym.:** NFR-PERF-01. **Zależy:** T2.2. **Testy:** integracyjne (zakres, walidacja parametrów, 404 dla nieznanego planu).

#### T2.4 Wybór planu i grup
- Ekran wyboru: rodzaj studiów → kierunek → semestr → grupy (drzewo z PDF-a); zapis w localStorage.
- Ekran startowy: wybrany plan albo kreator wyboru.
- **Wym.:** FR-PLAN-01, -02, -04 (lokalnie). **Zależy:** T2.1, T1.6. **Testy:** frontend (logika wyboru grup, zapis i odczyt preferencji).

#### T2.5 Widok tygodnia
- Siatka tygodnia z datami (desktop) / lista dni (telefon); nawigacja tydzień wstecz/naprzód/dziś; dni wolne z etykietą.
- Bez kalendarza dla okresu: szablon bez dat + komunikat.
- **Wym.:** FR-PLAN-06, -10, FR-CAL-04, NFR-UX-02. **Zależy:** T2.3, T2.4. **Testy:** frontend (stany komponentu, nawigacja).

#### T2.6 Szczegóły zajęć
- Panel/ekran szczegółów terminu: pełna nazwa, typ, sala, prowadzący, grupa, godziny.
- **Wym.:** FR-PLAN-09. **Zależy:** T2.5.

#### T2.7 Widok „teraz / następne”
- Trwające zajęcia, następne (z odliczaniem), reszta dnia; po zajęciach: pierwszy dzień z zajęciami.
- **Wym.:** FR-PLAN-07. **Zależy:** T2.3. **Testy:** frontend z wstrzykniętym zegarem (przed zajęciami, w trakcie, między, po, dzień wolny).

#### T2.8 Ukrywanie przedmiotów
- Lista przedmiotów planu z przełącznikami; filtr po stronie frontu.
- **Wym.:** FR-PLAN-03. **Zależy:** T2.4.

#### T2.9 Informacja o źródle i aktualności
- Czas ostatniej aktualizacji planu, link do PDF-a na degrze, informacja „nieoficjalny serwis”.
- **Wym.:** FR-APP-05, NFR-EXT-04.

**Wydanie v0.2.0** (merge do `main`, tag, CHANGELOG).

---

## M3: Wdrożenie MVP

#### T3.1 Domena i konto Cloudflare
- Research i wybór domeny (Q-11, decyzja odłożona), podpięcie do Cloudflare (DNS), HSTS i minimalna wersja TLS w ustawieniach strefy.

#### T3.2 Przygotowanie istniejącej VM Oracle Cloud
- Na start istniejąca VM, na której działa już inna aplikacja (Q-12). PlanPB działa obok niej, odizolowany:
  - osobny projekt Docker Compose (`planpb`), osobna sieć Dockera i osobny wolumen bazy;
  - limity pamięci i CPU dla kontenerów PlanPB (`mem_limit`, `cpus`), dobrane do zasobów VM (Q-15);
  - własny kontener PostgreSQL albo osobna baza i użytkownik na istniejącym serwerze, jeśli druga aplikacja już go ma;
  - osobna nazwa hosta w Cloudflare Tunnel (ten sam `cloudflared`, jeśli już działa, albo nowy tunel).
- Skrypt `deploy/setup-vm.sh` (idempotentny) instaluje tylko to, czego brakuje, i nie zmienia konfiguracji drugiej aplikacji.
  Pliki z repo (np. `docker-compose.prod.yml`) pobiera z `main` albo z tagu wydania, nie z domyślnego brancha (`develop`).
- Bez usług specyficznych dla Oracle: przeniesienie na inny serwer (np. Google Cloud) = skrypt + odtworzenie kopii.
- **Wym.:** NFR-REL-07. **Gotowe, gdy:** obie aplikacje działają, a restart PlanPB nie wpływa na drugą.

#### T3.3 Cloudflare Tunnel, Access i Pages
- Tunnel z VM do `origin.planpb.<domena>`; Cloudflare Access z service tokenem na tę nazwę hosta.
- Cloudflare Pages z integracją GitHub dla `degra-parser-web` (podglądy PR). **Production branch = `main`** ustawiony
  jawnie (domyślny branch repo to `develop`, Pages może go podpowiedzieć); `develop` i PR-y jako podglądy.
- Pages Function `functions/api/[[path]].ts` i `functions/cal/[[path]].ts`: proxy do źródła z service tokenem i nagłówkiem `X-Client-IP`.
- **Wym.:** NFR-SEC-01, -08, ADR-015. **Testy:** ręczne: bezpośrednie wywołanie `origin.…` bez tokenu → odrzucone;
  ciasteczko sesji ustawiane na domenie frontendu.

#### T3.4 Konfiguracja produkcyjna API
- `docker-compose.prod.yml`: `ASPNETCORE_ENVIRONMENT=Production`, baza bez wystawionego portu, `cloudflared` jako usługa.
- Odczyt IP klienta z `X-Client-IP`, nagłówki bezpieczeństwa (CSP w `_headers` Pages, `X-Content-Type-Options`,
  `Referrer-Policy`), usunięcie `UseHttpsRedirection` (TLS kończy się na Cloudflare).
- **Wym.:** NFR-SEC-08..10. **Testy:** integracyjne (IP klienta z nagłówka, nagłówki w środowisku Production).

#### T3.5 Pipeline wdrożenia API
- Workflow `deploy-api.yml`: build obrazu `linux/arm64` (najlepiej też `amd64`) → GHCR → migration bundle → aktualizacja na VM.
- Domyślny branch repo to `develop`, więc wdrożenie musi jawnie wskazywać `main`:
  - wyzwalacz `on: push: branches: [main]` (albo tagi `v*`), nie domyślny branch;
  - `workflow_dispatch` w UI podpowiada domyślny branch: job z warunkiem `if: github.ref == 'refs/heads/main'`;
  - workflowy `schedule:` (cron) zawsze działają na domyślnym branchu: nie używać ich do wdrożeń.
- **Wym.:** NFR-MAINT-04. **Gotowe, gdy:** merge do `main` (lub ręczne uruchomienie) wdraża nową wersję bez ręcznych kroków na serwerze.

#### T3.6 Kopie zapasowe
- `pg_dump` z crona, szyfrowanie, wysyłka do Cloudflare R2, retencja 14 dni; **wykonane odtworzenie testowe**
  na świeżej VM ze skryptu T3.2, opis procedury w README.
- **Wym.:** NFR-REL-04, NFR-REL-07.

#### T3.7 Monitoring
- Uptime monitor na `/health/sync` z powiadomieniem (e-mail opiekuna); rotacja logów (14 dni).
- **Wym.:** NFR-OBS-04, NFR-PRIV-02.

**Wydanie v0.3.0.**

---

## M4: Zmiany w planie

#### T4.1 Dopasowanie wersji planu (`ScheduleMatcher`)
- Algorytm B w `Domain/`. Wynik: pary z klasyfikacją `unchanged | moved | added | removed`.
- **Wym.:** FR-CHG-01. **Zależy:** T1.4.
- **Testy:** jednostkowe: przesunięcie, zamiana dwóch zajęć miejscami, kilka wystąpień tego samego klucza,
  zmiana tylko sali, dodanie, usunięcie, determinizm (ta sama para wejść → ten sam wynik).

#### T4.2 Historia zmian w synchronizacji
- Tabela `schedule_changes` + migracja; zapis zmian w tej samej transakcji co nowa wersja planu.
- Próg odrzucenia z T1.8 liczony z wyniku dopasowania.
- **Wym.:** FR-CHG-02, NFR-REL-02. **Zależy:** T4.1, T1.8.
- **Testy:** integracyjne (zmiana PDF-a → wpisy w historii; błąd w trakcie → brak częściowego zapisu).

#### T4.3 Endpoint historii zmian
- `GET /api/schedules/{id}/changes?since=`.
- **Wym.:** FR-CHG-04. **Testy:** integracyjne.

#### T4.4 Baner zmian w UI
- Zmiany dotyczące wybranych grup od ostatniej wizyty (czas ostatniej wizyty w localStorage, z kontem: `changes_seen_at`); lista szczegółów.
- **Wym.:** FR-CHG-03. **Zależy:** T4.3, T2.4. **Testy:** frontend (filtrowanie zmian po grupach).

**Wydanie v0.4.0.**

---

## M5: Konto anonimowe

#### T5.1 Model kont i sekretów
- Tabele `users`, `user_secrets` + migracja; `Auth/SecretService`: generowanie (base32 dla kodów, base64url dla tokenów), hashowanie, weryfikacja.
- **Wym.:** NFR-SEC-03, -04. **Testy:** jednostkowe (format i długość kodów, brak mylących znaków, hash), integracyjne (unikalność hash, kaskadowe usuwanie).

#### T5.2 Uwierzytelnianie ciasteczkiem i tworzenie konta
- Handler uwierzytelniania (ciasteczko → hash → sesja), `POST /api/account`, `GET /api/account`, `POST /api/account/logout`.
- Weryfikacja `Origin` dla metod modyfikujących; parametry ciasteczka wg NFR-SEC-02; przedłużanie sesji.
- **Wym.:** FR-ACC-02, -08, NFR-SEC-02, -05. **Zależy:** T5.1.
- **Testy:** integracyjne: utworzenie → ciasteczko z właściwymi atrybutami; dostęp bez ciasteczka → 401; obcy `Origin` → 403; wylogowanie unieważnia sesję.

#### T5.3 Kod odzyskiwania
- Zwracany przy tworzeniu; `POST /api/account/recovery-code`, `.../confirm`, `POST /api/account/recover`.
- **Wym.:** FR-ACC-03..05. **Testy:** integracyjne: odzyskanie działa; stary kod po wygenerowaniu nowego nie działa; błędny kod → 401 bez ujawniania szczegółów.

#### T5.4 Parowanie urządzeń
- `POST /api/account/pairing`, `POST /api/account/pair`; ważność 10 min, jednorazowość.
- **Wym.:** FR-ACC-06. **Testy:** integracyjne z `FakeTimeProvider`: wygaśnięcie, ponowne użycie, poprawne parowanie tworzy osobną sesję.

#### T5.5 Urządzenia, eksport i usunięcie konta
- `GET/DELETE /api/account/sessions`, `GET /api/account/export`, `DELETE /api/account`.
- **Wym.:** FR-ACC-07, -09, -10, NFR-PRIV-05. **Testy:** integracyjne (nie można usunąć cudzej sesji: 404; po usunięciu konta brak danych w żadnej tabeli).

#### T5.6 Rate limiting i limity danych
- `AddRateLimiter` z politykami z NFR-SEC-06; limit rozmiaru żądania; limit sesji na konto.
- **Wym.:** NFR-SEC-06, -07. **Testy:** integracyjne: przekroczenie limitu → 429.

#### T5.7 Zadanie czyszczące
- `CleanupService`: wygasłe kody parowania, konta nieaktywne 13 miesięcy (a od M6 wpisy po karencji).
- **Wym.:** NFR-PRIV-04. **Testy:** integracyjne z `FakeTimeProvider`.

#### T5.8 Frontend konta
- Okno kodu odzyskiwania (kopiuj, pobierz, QR, „Zapisałem”, „Przypomnij później”), baner przypomnienia,
  ekran odzyskiwania, parowanie (pokaz QR + kodu; wpisanie kodu / skan), lista urządzeń, usunięcie konta.
- **Wym.:** FR-ACC-03..11. **Zależy:** T5.2..T5.5. **Testy:** frontend (stany okien, obsługa błędów 401/429).

#### T5.9 Preferencje na serwerze
- `PUT /api/account/preferences`; po utworzeniu konta przeniesienie preferencji z localStorage.
- **Wym.:** FR-PLAN-04. **Testy:** integracyjne + frontend (migracja z localStorage).

#### T5.10 Strona „Prywatność”
- Treść zgodna z NFR-PRIV (jakie dane, retencja, usunięcie, ciasteczko sesji).
- **Wym.:** FR-APP-01.

#### T5.11 Testy E2E: konfiguracja i scenariusz konta
- Playwright + job CI; scenariusz: utworzenie konta → zapis kodu → nowy kontekst przeglądarki → odzyskanie → te same preferencje.
- **Gotowe, gdy:** E2E działa w CI.

**Wydanie v0.5.0.**

---

## M6: Notatki i reguły serii

#### T6.1 Wpisy: model i API
- Tabela `notes` + migracja; CRUD `/api/notes` z walidacją (rodzaje, pola `moved_to_*` tylko dla `moved`, długość tekstu, limit liczby).
- **Wym.:** FR-NOTE-01..04, NFR-SEC-07. **Zależy:** T5.2.
- **Testy:** integracyjne: walidacja; cudzy wpis → 404; limit → 422/429.

#### T6.2 Reguły serii: model i API
- Tabela `series_rules` + migracja; CRUD `/api/series-rules`.
- **Wym.:** FR-RULE-01. **Testy:** integracyjne jak w T6.1.

#### T6.3 Generator terminów z korektami
- Rozszerzenie `OccurrenceGenerator`: reguły, wpisy, pierwszeństwo, status „niepewny”; `/api/occurrences` uwzględnia dane zalogowanego użytkownika.
- **Wym.:** FR-RULE-03, FR-NOTE-09, FR-PLAN-08. **Zależy:** T2.2, T6.1, T6.2.
- **Testy:** jednostkowe: każda kombinacja pierwszeństwa; przeniesienie na dzień wolny; reguła `dates`.

#### T6.4 Przenoszenie wpisów przy zmianie planu
- `Domain/NoteRelocator` (algorytm C) + integracja z synchronizacją (ta sama transakcja co T4.2); karencja i przywracanie; CleanupService usuwa po 14 dniach.
- **Wym.:** FR-NOTE-05..07, NFR-REL-02, -03. **Zależy:** T4.2, T6.1, T6.2.
- **Testy:** jednostkowe (przypadki z 6.1 pkt 4); integracyjne: pełna ścieżka „zmiana PDF-a → przeniesione wpisy → komunikat”.

#### T6.5 Komunikaty dla użytkownika
- `GET /api/account/notifications`: zmiany w planie dla grup użytkownika, przeniesione wpisy, wpisy `needs_review`, wpisy w karencji.
- **Wym.:** FR-NOTE-08, FR-CHG-03. **Zależy:** T6.4.

#### T6.6 UI wpisów
- Dodawanie i edycja z poziomu terminu; odwołane przekreślone; przeniesione w nowym miejscu z adnotacją; wpisy do dnia bez zajęć.
- **Wym.:** FR-NOTE-01..04, -09. **Zależy:** T6.3. **Testy:** frontend.

#### T6.7 Edytor terminów (reguły)
- Mini-kalendarz semestru z zaznaczonymi terminami; szybkie wzorce; zakres od–do; wybór pojedynczych dat.
- **Wym.:** FR-RULE-01, -02. **Testy:** frontend (konwersja zaznaczeń ↔ reguła).

#### T6.8 Obsługa „do sprawdzenia” i terminów niepewnych
- Lista wpisów wymagających decyzji z akcjami (wybierz termin, usuń); wyróżnienie terminów niepewnych.
- **Wym.:** FR-NOTE-06, FR-PLAN-08.

#### T6.9 E2E: notatka przetrwa zmianę planu
- Scenariusz: notatka → podmiana PDF-a w fałszywym źródle → synchronizacja → notatka w nowym terminie i komunikat.

**Wydanie v0.6.0.**

---

## M7: Kalendarz (`.ics`)

#### T7.1 Generator `.ics`
- `Domain/IcsWriter` wg §4.4 G.
- **Wym.:** FR-ICS-04, -05, NFR-TIME-03. **Testy:** jednostkowe: escapowanie, zawijanie linii, `VTIMEZONE`, stabilny `UID` po przeniesieniu, tydzień zmiany czasu;
  walidacja wyniku parserem `.ics` (np. biblioteka Ical.Net w testach).

#### T7.2 Jednorazowy eksport
- `GET /api/export.ics?scheduleId&groups&weeks` (bez konta: szablon + kalendarz; z kontem: + korekty).
- **Wym.:** FR-ICS-01, NFR-PERF-02. **Zależy:** T7.1, T6.3. **Testy:** integracyjne (nagłówki `Content-Type: text/calendar`, zakres tygodni).

#### T7.3 Subskrypcja
- Sekret `calendar`, `POST /api/account/calendar-feed`, `GET /cal/{token}.ics`; opcja FR-ICS-06 w preferencjach.
- **Wym.:** FR-ICS-02, -03, -06, NFR-SEC-12. **Testy:** integracyjne: nowy token unieważnia stary; nieznany token → 404; brak tokenu w logach.

#### T7.4 UI eksportu i subskrypcji
- Ekran: pobierz plik (wybór tygodni), włącz subskrypcję (tworzy konto, jeśli trzeba), kopiuj link, przycisk `webcal://`, instrukcje dla iOS / Google / Outlook, generowanie nowego linku.
- **Wym.:** FR-ICS-07.

#### T7.5 Testy ręczne kalendarza
- Lista kontrolna 6.4 (kalendarz); wyniki zapisane w PR wydania.

**Wydanie v0.7.0.**

---

## M8: Nauczyciele i konsultacje

#### T8.1 Parsery HTML degry dla nauczycieli
- Lista (`<option value>`), plan nauczyciela (lista „Szczegółowy rozkład zajęć”, konsultacje). Pliki testowe w `testData/degra-html/`.
- **Wym.:** NFR-EXT-03. **Testy:** jednostkowe na zapisanych plikach; zmieniona struktura → czytelny błąd, nie pusty wynik.

#### T8.2 Synchronizacja nauczycieli
- Tabele `teachers`, `teacher_consultations` + migracja; `TeacherSyncService` (raz na dobę, w nocy, sekwencyjnie).
- **Wym.:** FR-TCH-01, NFR-EXT-01. **Zależy:** T8.1. **Testy:** integracyjne z fałszywym HTTP.

#### T8.3 Dopasowanie nazwisk
- `Domain/TeacherNameMatcher` (algorytm E).
- **Wym.:** FR-TCH-02, -05. **Testy:** jednostkowe na rzeczywistych nazwach z PDF-ów w `testData/` (w tym przypadki niejednoznaczne).

#### T8.4 API i UI
- `GET /api/teachers/{id}`; w szczegółach zajęć link do degry i konsultacje.
- **Wym.:** FR-TCH-03, -04. **Zależy:** T8.2, T8.3, T2.6.

**Wydanie v0.8.0.**

---

## M9: PWA i dopracowanie

#### T9.1 PWA
- Manifest, ikony, service worker (`@angular/pwa`), zachowanie po aktualizacji wersji.
- **Wym.:** FR-APP-02.

#### T9.2 Odczyt offline
- Cache ostatnio pobranych terminów; informacja „dane z [czas], brak połączenia”.
- **Wym.:** FR-APP-03.

#### T9.3 Tryb ciemny, link konfiguracji, link do wolnych sal
- **Wym.:** FR-APP-04, FR-PLAN-05, FR-APP-06.

#### T9.4 Audyt dostępności i wydajności
- Lighthouse / axe na głównych ekranach; poprawki do NFR-UX-03, NFR-PERF-03, -04.

#### T9.5 Wydanie 1.0
- Testy ręczne z 6.4 (PWA), aktualizacja dokumentacji, CHANGELOG, tag v1.0.0.

---

## Procedura cykliczna: nowy semestr

Wykonywana raz na semestr, gdy uczelnia opublikuje kalendarz (zwykle przed 1 października i przed semestrem letnim).
Przypomnienie: cykliczne issue w GitHubie oraz ostrzeżenie z FR-CAL-08.

1. Pobranie obrazka kalendarza ze strony głównej degry (`https://degra.wi.pb.edu.pl/rozklady/rozklad.php?page=st`),
   zapis w `parser/degra.parser/testData/calendar/<semestr>.png`.
2. `calendar-import` → `Calendar/<semestr>.json` (albo ręczne przepisanie, jeśli narzędzie zgłosi błąd).
3. Porównanie podglądu (FR-CAL-07) z obrazkiem; kontrola dni wolnych z harmonogramem roku akademickiego
   (zarządzenie rektora, PDF na `pb.edu.pl`).
4. PR z plikiem JSON i obrazkiem; walidacja w CI (test seedu); merge i wdrożenie.
5. Sprawdzenie listy planów na degrze (nowe semestry kierunków `INF1`, `INF2`) i `/health/sync` po pierwszej synchronizacji.

---

## Backlog (po v1.0)

| Pozycja | Wymaganie |
|---|---|
| Korekty i reguły współdzielone w grupie (starosta) | FR-RULE-04 |
| Passkey jako metoda logowania | FR-ACC-12 |
| Powiadomienia push / webhook Discord o zmianach w planie | FR-CHG-05 |
| Studia niestacjonarne (zjazdy) | 01, §1.5 |
| Porównanie planów ze znajomymi (wspólne okienka) | — |
