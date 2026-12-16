# 3. Wymagania niefunkcjonalne

Założenie skali: do kilku tysięcy kont, kilkaset aktywnych dziennie, jedna instancja API i jedna baza
PostgreSQL na jednej maszynie wirtualnej (Oracle Cloud, darmowy pakiet), frontend na Cloudflare Pages.
Wymagania są dobrane do tej skali, bez przewymiarowania. Hosting opisuje ADR-015.

## 3.1 Wydajność (NFR-PERF)

| ID | Wymaganie |
|---|---|
| NFR-PERF-01 | `GET` terminów dla jednego tygodnia: p95 < 300 ms po stronie serwera |
| NFR-PERF-02 | Generowanie `.ics` na cały semestr: p95 < 500 ms |
| NFR-PERF-03 | Pierwsze wyświetlenie planu na telefonie (4G, zimny cache): < 2,5 s do treści (LCP) |
| NFR-PERF-04 | Rozmiar początkowego bundla frontendu (gzip): < 250 kB |
| NFR-PERF-05 | Runda synchronizacji wszystkich planów nie blokuje obsługi żądań i kończy się w < 2 min |

## 3.2 Bezpieczeństwo (NFR-SEC)

| ID | Wymaganie |
|---|---|
| NFR-SEC-01 | Cały ruch przez HTTPS (certyfikaty Cloudflare), HSTS włączone w Cloudflare |
| NFR-SEC-02 | Sesja w ciasteczku `HttpOnly; Secure; SameSite=Lax; Path=/`, ustawianym przez serwer, ważność 400 dni (limit Chrome), przedłużana przy użyciu |
| NFR-SEC-03 | Wszystkie sekrety (sesja, kod odzyskiwania, kod parowania, token kalendarza) generowane przez `RandomNumberGenerator`; w bazie przechowywany wyłącznie hash SHA-256 |
| NFR-SEC-04 | Entropia: token sesji 256 bitów, kod odzyskiwania ≥ 100 bitów (20 znaków base32), kod parowania 40 bitów (8 znaków base32, ważny 10 min, jednorazowy), token kalendarza 256 bitów |
| NFR-SEC-05 | Ochrona CSRF: `SameSite=Lax` + weryfikacja nagłówka `Origin` dla metod modyfikujących; żądania `GET` nie zmieniają stanu |
| NFR-SEC-06 | Rate limiting (limity orientacyjne, konfigurowalne): tworzenie konta 5/h/IP; odzyskiwanie i parowanie 10/h/IP; zapisy 60/min/użytkownika; ogólnie 300/min/IP |
| NFR-SEC-07 | Limity danych: 500 wpisów i 100 reguł na użytkownika, 1000 znaków na treść wpisu, 20 sesji na konto, 16 kB na ciało żądania |
| NFR-SEC-08 | Serwer API nie ma otwartych portów HTTP: ruch wyłącznie przez Cloudflare Tunnel, a nazwa hosta źródła jest chroniona przez Cloudflare Access (service token), więc ominięcie proxy jest niemożliwe. IP klienta do rate limitingu pochodzi z nagłówka ustawianego przez proxy na Cloudflare, któremu API ufa tylko przy poprawnym tokenie |
| NFR-SEC-09 | Treści użytkownika nie są renderowane jako HTML (Angular interpolacja, zakaz `innerHTML` dla treści użytkownika); nagłówek Content-Security-Policy w produkcji |
| NFR-SEC-10 | Żadnych sekretów w repozytorium; konfiguracja produkcyjna przez zmienne środowiskowe |
| NFR-SEC-11 | Zależności monitorowane automatycznie (Dependabot dla NuGet, npm i GitHub Actions) |
| NFR-SEC-12 | Tokeny i kody nie trafiają do logów ani do URL-i, z wyjątkiem tokenu kalendarza, który z natury jest w URL-u (dlatego jest osobny, tylko do odczytu i odnawialny) |

## 3.3 Prywatność (NFR-PRIV)

| ID | Wymaganie |
|---|---|
| NFR-PRIV-01 | Nie zbieramy danych identyfikujących: e-maila, imienia, numeru albumu |
| NFR-PRIV-02 | Adresy IP są używane tylko w pamięci do rate limitingu; nie są zapisywane w bazie. Logi serwera z IP przechowywane maks. 14 dni |
| NFR-PRIV-03 | Brak analityki zewnętrznej i ciasteczek śledzących; jedyne ciasteczko to sesja (niezbędne, nie wymaga zgody) |
| NFR-PRIV-04 | Konta nieaktywne przez 13 miesięcy są usuwane automatycznie wraz z danymi |
| NFR-PRIV-05 | Użytkownik może usunąć konto i wszystkie dane jednym działaniem (FR-ACC-09) oraz pobrać je (FR-ACC-10) |
| NFR-PRIV-06 | Notatki mogą zawierać dane osobowe wpisane przez użytkownika; są dostępne wyłącznie dla właściciela konta |
| NFR-PRIV-07 | Dane prowadzących (imię, nazwisko, tytuł, plan, konsultacje) przetwarzamy tylko w zakresie publikowanym przez degrę i w tym samym celu (informacja o zajęciach); nauczyciel usunięty z degry jest usuwany przy kolejnej synchronizacji |

## 3.4 Niezawodność i poprawność danych (NFR-REL)

| ID | Wymaganie |
|---|---|
| NFR-REL-01 | Awaria degry lub błąd parsowania nie wpływa na serwowanie danych: zawsze obowiązuje ostatnia poprawna wersja planu |
| NFR-REL-02 | Zapis nowej wersji planu, historii zmian i przeniesienie wpisów użytkowników odbywa się w jednej transakcji |
| NFR-REL-03 | Żadna automatyczna operacja nie usuwa danych użytkownika natychmiast: obowiązuje karencja 14 dni (miękkie usuwanie) |
| NFR-REL-04 | Kopia zapasowa bazy raz na dobę (`pg_dump`, szyfrowana), przechowywanie 14 dni w Cloudflare R2 (poza serwerem aplikacji); procedura odtworzenia sprawdzona przynajmniej raz |
| NFR-REL-05 | Dostępność: best effort, docelowo > 99% w miesiącu. Bez wymogu wysokiej dostępności (jedna instancja) |
| NFR-REL-07 | Maszynę wirtualną da się odtworzyć od zera w < 1 h: skrypt instalacyjny w repozytorium (Docker, cloudflared, cron kopii) + odtworzenie bazy z R2. Darmowe maszyny Oracle mogą zostać odebrane (R-12) |
| NFR-REL-06 | Migracje bazy są wstecznie kompatybilne w ramach jednego wdrożenia (najpierw dodanie kolumny, później usunięcie) |

## 3.5 Czas i strefy czasowe (NFR-TIME)

| ID | Wymaganie |
|---|---|
| NFR-TIME-01 | Daty i godziny zajęć oraz wpisów przechowywane jako czas lokalny (`DateOnly` + `TimeOnly`, typy `date` i `time` w PostgreSQL), w strefie Europe/Warsaw |
| NFR-TIME-02 | Znaczniki techniczne (utworzenie, aktualizacja, ostatnia aktywność) jako `timestamptz` w UTC |
| NFR-TIME-03 | Plik `.ics` zawiera `VTIMEZONE` dla Europe/Warsaw, a wydarzenia `TZID=Europe/Warsaw`; testy obejmują tygodnie zmiany czasu (marzec, październik) |
| NFR-TIME-04 | Kod korzysta z `TimeProvider` (backend) i wstrzykiwalnego zegara (frontend), co pozwala testować logikę zależną od daty |

## 3.6 Kompatybilność i dostępność (NFR-UX)

| ID | Wymaganie |
|---|---|
| NFR-UX-01 | Obsługiwane przeglądarki: Safari iOS, Chrome Android oraz Chrome, Firefox, Edge i Safari na desktopie (po dwie ostatnie wersje główne) |
| NFR-UX-02 | Mobile-first: poprawny układ od szerokości 360 px, bez przewijania w poziomie w widoku dnia |
| NFR-UX-03 | Dostępność zgodna z WCAG 2.1 AA w zakresie: kontrast, obsługa klawiaturą, etykiety formularzy, cele dotykowe ≥ 44 px, informacja nie przekazywana tylko kolorem |
| NFR-UX-04 | Interfejs w języku polskim |
| NFR-UX-05 | Subskrypcja kalendarza sprawdzona w: Kalendarz iOS, Google Calendar, Outlook |

## 3.7 Utrzymanie i jakość kodu (NFR-MAINT)

| ID | Wymaganie |
|---|---|
| NFR-MAINT-01 | Każda zmiana przechodzi CI: build, lint, testy backendu i frontendu (istniejące workflow) |
| NFR-MAINT-02 | Logika domenowa (dopasowanie zajęć, generowanie terminów, normalizacja nazwisk, generowanie `.ics`) jest w czystych klasach bez zależności od bazy i HTTP i ma testy jednostkowe |
| NFR-MAINT-03 | Każdy znaleziony błąd parsera dostaje test regresyjny z fragmentem PDF-a lub HTML-a w `testData/` |
| NFR-MAINT-04 | Zmiany schematu bazy wyłącznie przez migracje EF Core; w produkcji migracje stosowane krokiem wdrożenia (migration bundle) |
| NFR-MAINT-05 | Konfiguracja (interwały, limity, adresy degry) w `appsettings` z opcjami typowanymi i walidacją przy starcie (`ValidateOnStart`) |
| NFR-MAINT-06 | Kontrakt API opisany przez OpenAPI (istniejące `AddOpenApi`); modele frontendu zgodne z kontraktem |
| NFR-MAINT-07 | Język: kod, komentarze, komunikaty logów, nazwy w bazie, README, commity i opisy PR po angielsku. Dokumentacja projektowa w `docs/` po polsku. Tekst interfejsu po polsku (NFR-UX-04) |

## 3.8 Obserwowalność (NFR-OBS)

| ID | Wymaganie |
|---|---|
| NFR-OBS-01 | Logi strukturalne (istniejący `ILogger` z parametrami), bez danych wrażliwych |
| NFR-OBS-02 | Endpointy zdrowia: `/health/db` (istnieje), `/health/sync` (wiek ostatniej udanej synchronizacji; błąd, gdy > 2 h) |
| NFR-OBS-03 | Ostrzeżenia parsera (`Schedule.Warnings`) i odrzucone wersje planu są logowane na poziomie Warning |
| NFR-OBS-04 | Zewnętrzny monitoring dostępności (np. darmowy uptime monitor) sprawdza `/health/sync` |

## 3.9 Relacja z degrą (NFR-EXT)

| ID | Wymaganie |
|---|---|
| NFR-EXT-01 | Obciążenie degry: PDF-y nie częściej niż co 15 min, lista planów co 6 h, nauczyciele raz na dobę w nocy; żądania sekwencyjnie, nie równolegle |
| NFR-EXT-02 | User-Agent z nazwą aplikacji i linkiem do repozytorium, np. `PlanPB/1.0 (+https://github.com/...)`, bez danych osobowych |
| NFR-EXT-03 | Zmiana struktury HTML degry powoduje ostrzeżenie w logach i zachowanie ostatnich danych, a nie cichą utratę danych |
| NFR-EXT-04 | W aplikacji widoczna informacja, że dane pochodzą z degry, z linkiem do oryginału, i że PlanPB nie jest oficjalnym serwisem Politechniki Białostockiej. Bez logo, kolorystyki i innych elementów identyfikacji wizualnej uczelni |
| NFR-EXT-05 | Projekt niekomercyjny: bez reklam i opłat. Kontakt z administratorem degry w razie rozwoju projektu ponad grono znajomych albo wątpliwości prawnych (zob. 08, R-05) |
