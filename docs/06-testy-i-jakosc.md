# 6. Testy, jakość i proces pracy

## 6.1 Strategia testów

| Poziom | Co testujemy | Narzędzia | Gdzie | Uruchamianie |
|---|---|---|---|---|
| **Parser** | Wynik parsowania prawdziwych PDF-ów: inwarianty (istnieje) i porównanie z zatwierdzonym wynikiem (golden file) | xUnit | `parser/.../degra.parser.test` | lokalnie + CI |
| **Domena (jednostkowe)** | `ClassKey`, `ScheduleMatcher`, `NoteRelocator`, `OccurrenceGenerator`, `TeacherNameMatcher`, `IcsWriter`, parsery HTML degry, generowanie i weryfikacja sekretów | xUnit | `api.UnitTests` (nowy) | lokalnie przy każdej zmianie + CI |
| **Integracyjne API** | Endpointy, uwierzytelnianie, rate limiting, migracje, transakcja synchronizacji, seed kalendarza | xUnit + Testcontainers + WebApplicationFactory (istnieje) | `api.IntegrationTests` | CI, lokalnie z Dockerem |
| **Frontend jednostkowe** | Serwisy, filtr grup, wyliczenia dat, komponenty (renderowanie stanów: ładowanie, błąd, puste) | Vitest (istnieje) | `degra-parser-web/src` | lokalnie + CI |
| **E2E** | Krytyczne ścieżki: wybór grup → plan; utworzenie konta → notatka → odzyskanie konta na „drugim urządzeniu” | Playwright | `degra-parser-web/e2e` | CI (od M5) |
| **Ręczne** | Subskrypcja kalendarza w iOS, Google Calendar i Outlook; PWA na iPhonie i Androidzie | lista kontrolna 6.4 | — | przed wydaniem M7 i M9 |

### Zasady

1. **Logika domenowa najpierw testami jednostkowymi.** Algorytmy z [04-architektura.md](04-architektura.md) §4.4
   powstają razem z testami (najlepiej test-first). Nie wymagają bazy ani HTTP.
2. **Czas zawsze wstrzykiwany.** `TimeProvider` / `FakeTimeProvider` w .NET (już używany w testach synchronizacji),
   wstrzykiwalny zegar we froncie. Zakaz `DateTime.Now` w logice.
3. **Dane testowe z rzeczywistości.**
   - PDF-y w `parser/degra.parser/testData/` (istnieją); każdy błąd parsera → nowy PDF lub fragment + test.
   - Zapisane strony HTML degry (lista planów, lista nauczycieli, plan nauczyciela) w `testData/degra-html/`.
   - Pary wersji planu (przed i po zmianie) dla testów dopasowania: tworzone z istniejących PDF-ów
     przez modyfikację sparsowanego JSON-a.
4. **Przypadki brzegowe obowiązkowe** dla:
   - generatora terminów: dzień wolny, tygodnie I, II, I/II i X, początek i koniec semestru, zmiana czasu (DST);
   - dopasowania: kilka wystąpień tego samego klucza, zamiana dwóch zajęć miejscami, masowe zniknięcie (> 30%);
   - przenoszenia wpisów: wpis w przeszłości, termin docelowy w dzień wolny, powrót zajęć w karencji;
   - `.ics`: znaki specjalne w nazwach (przecinek, średnik, polskie znaki), długie linie;
   - konta: wygasły kod parowania, ponowne użycie kodu, stary kod odzyskiwania po wygenerowaniu nowego, przekroczenie limitów.
5. **Testy bezpieczeństwa w integracyjnych:** dostęp do cudzych wpisów zwraca 404 (nie 403, żeby nie ujawniać istnienia),
   żądanie modyfikujące z obcym `Origin` jest odrzucane, przekroczenie rate limitu zwraca 429.
6. **Golden files parsera:** zatwierdzony wynik parsowania każdego PDF-a z `testData/` zapisany jako JSON.
   Test porównuje wynik z plikiem; świadoma zmiana = aktualizacja pliku w tym samym PR (widoczna w review).

### Pokrycie

Mierzone (coverlet istnieje w projektach testowych), raportowane w CI, bez twardego progu blokującego.
Cel orientacyjny: ≥ 80% linii dla `Domain/` i parsera. Ważniejsze od procentu są przypadki brzegowe z punktu 4.

## 6.2 Definition of Done (dla każdego zadania)

- [ ] Kod spełnia kryteria akceptacji zadania i powiązanych wymagań (FR/NFR).
- [ ] Testy na właściwym poziomie (6.1) dodane i przechodzą; dla błędu: test regresyjny, który wcześniej nie przechodził.
- [ ] CI zielone (build, lint, testy backendu i frontendu).
- [ ] Zmiany schematu bazy jako migracja EF Core, sprawdzona na czystej bazie i na bazie z danymi.
- [ ] Nowa konfiguracja ma wartości domyślne, walidację i wpis w `env.example` / README, jeśli dotyczy.
- [ ] Brak sekretów, tokenów i danych osobowych w logach i w repozytorium.
- [ ] UI: sprawdzone na szerokości 360 px i na desktopie; stany ładowania, błędu i pusty.
- [ ] Dokumentacja (`docs/`, README) zaktualizowana, jeśli zadanie zmienia zakres, model danych, API albo decyzje.
- [ ] Self-review diffu przed merge (lub review drugiej osoby, jeśli dołączy).

## 6.3 Proces pracy

### Język

Zgodnie z ADR-016: kod, komentarze, logi, nazwy w bazie, README, commity i PR-y po angielsku; `docs/` po polsku; UI po polsku.

### Branche

- `main`: wersja produkcyjna; merge tylko z `develop` (wydanie kamienia milowego) albo hotfix.
- `develop`: integracja; merge zadań przez PR. **Domyślny branch repozytorium**: szablon PR-a działa od razu,
  a `Closes #N` w opisie PR-a zamyka issue (i kartę na tablicy) przy merge'u zadania.
- Branche zadań: `feature/T1.4-class-key`, `fix/...`, `docs/...`, z `develop`.
- Jedno zadanie z planu = jeden PR (duże zadania można dzielić, małe łączyć w jeden PR).

### Pull requesty

- Tytuł po angielsku z numerem zadania: `T1.4: Add ClassKey`.
- Opis: co i dlaczego, jak przetestowano, powiązane wymagania (FR/NFR), zrzut ekranu przy zmianach UI.
- CI musi przejść; zalecany squash merge.

### CI

Istniejące workflow pozostają, z rozszerzeniami (T0.2):

- uruchamianie także dla PR do `develop` z dowolnego brancha (już jest) i dla pushy do branchy `feature/**`;
- osobny job testów jednostkowych `api.UnitTests` (szybki, bez Dockera);
- Dependabot (NuGet, npm, GitHub Actions);
- od M5: job E2E (Playwright) na zbudowanej aplikacji z bazą w kontenerze.

### Wersjonowanie i wydania

- Wydanie = merge `develop` → `main` po zakończeniu kamienia milowego, tag `vX.Y.0` (M2 = v0.2.0 itd., M9 = v1.0.0).
- `CHANGELOG.md` w katalogu głównym, wpis przy każdym wydaniu (sekcje: Dodane, Zmienione, Naprawione).

## 6.4 Lista kontrolna testów ręcznych

**Kalendarz (przed wydaniem M7):**

- [ ] iOS: dodanie subskrypcji (Ustawienia → Kalendarz → Konta → Dodaj subskrybowany kalendarz), terminy widoczne, polskie znaki poprawne.
- [ ] iOS: zmiana korekty w aplikacji → po odświeżeniu kalendarza zmiana widoczna, bez duplikatów.
- [ ] Google Calendar: dodanie z URL, terminy i strefa czasowa poprawne.
- [ ] Outlook (web): dodanie subskrypcji.
- [ ] Tydzień zmiany czasu: godziny zajęć niezmienione.
- [ ] Jednorazowy plik `.ics`: import na iPhonie i w Google Calendar.
- [ ] Wygenerowanie nowego tokenu → stary URL zwraca 404.

**Konto (przed wydaniem M5):**

- [ ] Utworzenie konta na telefonie, zapis kodu odzyskiwania, wyczyszczenie danych przeglądarki, odzyskanie konta.
- [ ] Parowanie: telefon → laptop przez QR i przez kod tekstowy.
- [ ] Wylogowanie laptopa z listy urządzeń na telefonie.
- [ ] Usunięcie konta → dane niedostępne, kod odzyskiwania nie działa.

**PWA (przed wydaniem M9):**

- [ ] Instalacja na iOS (Udostępnij → Do ekranu początkowego) i Androidzie.
- [ ] Odczyt planu w trybie samolotowym (jeśli FR-APP-03).
