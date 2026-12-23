# 8. Ryzyka, otwarte pytania i założenia

## 8.1 Otwarte pytania

| ID | Pytanie | Blokuje | Kto / jak ustalić |
|---|---|---|---|
| **Q-11** | Domena: jaka nazwa i końcówka? Domen `.pl` nie da się kupić w Cloudflare Registrar: kupujemy u polskiego rejestratora i przenosimy DNS do Cloudflare. Przy nazwie z „pb” zob. R-13. **Odłożone** do researchu | T3.1 | Opiekun |
| **Q-15** | Istniejąca VM: jaki kształt (Ampere A1 ARM czy E2.1.Micro AMD z 1 GB RAM) i ile pamięci jest wolne? Czy druga aplikacja używa już PostgreSQL, Dockera, `cloudflared` albo nginx na portach 80/443? | T3.2 | Opiekun |

## 8.2 Pytania z odpowiedziami

| ID | Pytanie | Odpowiedź (grudzień 2026) | Wpływ na dokumentację |
|---|---|---|---|
| Q-01 | Jak oznaczone są tygodnie w PDF-ach? | Trójkątne pola w komórce | Parser zapisuje je jako `WeekPattern` (T1.3). FR-SYN-04, T1.3; legenda: Q-09 |
| Q-02 | Skąd kalendarz akademicki? | Jeden obrazek od uczelni: tygodnie I, II, I/II, X; dni wolne na czerwono | Typ tygodnia zamiast parzystości; ręczne przepisanie do JSON-a. FR-CAL, §4.3, ADR-002, T1.5; szczegóły: Q-10 |
| Q-03 | Hosting | Cloudflare (frontend) + darmowa VM Oracle Cloud (serwer) | ADR-015, §4.6, NFR-SEC-08, NFR-REL-04/07, M3 przebudowany; domena: Q-11 |
| Q-04 | Co robi „Rozkład spersonalizowany” degry? | Lista tekstowa zajęć dla podanych numerów grup; bez tygodni I/II, struktury grup i skrótów | PDF zostaje głównym źródłem (ADR-014); lista tekstowa do kontroli parsera (T1.10); tabela w 01 §1.4 |
| Q-05 | Kontakt z administratorem degry? | Nie na tym etapie: projekt portfolio dla znajomych, niekomercyjny, dane publiczne. Kontakt, gdy projekt się rozrośnie albo pojawią się wątpliwości prawne | NFR-EXT-05, R-05, 01 §1.5 „Charakter projektu” |
| Q-06 | Zakres kierunków | Na start kilka, z możliwością rozszerzenia | Lista kierunków w konfiguracji: FR-SYN-01, T1.6; które: Q-13 |
| Q-07 | Nazwa aplikacji | **PlanPB**; domena może się różnić | Nazwa w docs, UID `.ics`, User-Agent; R-13 |
| Q-08 | Język | `docs/` po polsku; README, kod i komentarze po angielsku | ADR-016, NFR-MAINT-07, T0.4, 06 §6.3 |
| Q-09 | Który trójkąt to tydzień I? | Lewy górny, ale przypisanie ma być zmienialne. Przykład: `isi5.pdf` (INF1, sem. 5) | FR-SYN-04, T1.3 (opcja w konfiguracji); odkryte zajęcia naprzemienne → `week_pattern` w pozycjach (§4.4, ADR-003) |
| Q-10 | Co oznacza tydzień X? | Brak zajęć | Dni tygodnia X zapisywane jako wolne (FR-CAL-01, §4.3); pozostałe wątki w Q-14 |
| Q-12 | Konto Oracle | Istniejąca VM z inną aplikacją o małym ruchu; później ewentualnie przeniesienie (np. Google Cloud) | T3.2: izolacja na wspólnej VM, przenośność; R-14; zasoby VM: Q-15 |
| Q-13 | Kierunki na start | `INF1`, `INF2`; później ewentualnie pozostałe z listy (nie więcej) | FR-SYN-01, T1.6 |
| Q-14 | Kalendarz: (a) co oznacza tydzień I/II? (b) czy są zamiany dni? (c) skąd brać kalendarz? | (a) Odbywają się zajęcia z obu typów tygodni, w miarę możliwości: organizacja tego tygodnia jest umowna. (b) Są (np. 17.06 i 23.06.2027 „wg rozkładu na piątek”, w przypisie harmonogramu rektora), ale **pomijamy je**. (c) Obrazek z typami tygodni: strona główna degry (`rozklad.php?page=st`); dni wolne także w harmonogramie roku akademickiego (zarządzenie rektora, PDF na `pb.edu.pl`, bez typów tygodni) | I/II = `both`, terminy z obu wzorców (algorytm D, FR-PLAN-08: niepewne); zamiany dni usunięte z FR-CAL-01, FR-PLAN-06/10, modelu (`acts_as_weekday`, `swaps`) i ADR-002; źródła w procedurze nowego semestru (07) |

## 8.3 Założenia

| ID | Założenie | Skutek, jeśli nieprawdziwe |
|---|---|---|
| A-01 | Plany na degrze mają stały format PDF, obsługiwany przez obecny parser | Prace nad parserem przed M1 |
| A-02 | Jedna instancja API i jedna baza wystarczą dla przewidywanej liczby użytkowników | Przegląd NFR-PERF, ewentualnie cache odpowiedzi |
| A-03 | Zmiana planu w trakcie semestru zwykle przesuwa zajęcia, rzadko zmienia ich nazwę | Częstsze „usunięcia”, więcej pracy dla użytkowników mimo karencji |
| A-04 | Studenci dodają subskrypcję kalendarza przez URL (iOS i Google to obsługują) | Wymagana dodatkowa instrukcja albo tylko eksport plików |
| A-05 | Projekt rozwija jedna osoba po godzinach | Kolejność i zakres kamieni milowych dopasowane do tego założenia |
| A-06 | Dane na degrze są publicznie dostępne bez logowania i mogą być przetwarzane w celu niekomercyjnym, informacyjnym | Kontakt z administratorem degry / uczelnią, ograniczenie zakresu (R-05) |
| A-07 | Darmowe pakiety Cloudflare (Pages, Functions: 100 tys. żądań dziennie, R2: 10 GB) i Oracle Always Free wystarczą | Przejście na płatny plan albo inny hosting (ADR-015 do rewizji) |

## 8.4 Ryzyka

Skala: prawdopodobieństwo (P) i wpływ (W): niskie / średnie / wysokie.

| ID | Ryzyko | P | W | Przeciwdziałanie |
|---|---|---|---|---|
| R-01 | Zmiana formatu PDF lub struktury HTML degry psuje parsowanie | śr. | wys. | Walidacja wyniku (T1.8), zachowanie ostatnich danych, golden files, kontrola listą tekstową (T1.10), monitoring `/health/sync`, alert |
| R-02 | Błąd dopasowania wersji planu przenosi lub usuwa wpisy niezgodnie z intencją | śr. | wys. | Algorytm deterministyczny, rozbudowane testy (T4.1, T6.4), karencja, `needs_review` zamiast zgadywania, komunikaty dla użytkownika |
| R-03 | Brak lub błędnie przepisany kalendarz akademicki daje złe daty w kalendarzach użytkowników | śr. | wys. | Import z obrazka po kolorach (T1.11) zamiast przepisywania, podgląd w układzie obrazka, walidacja pliku, ostrzeżenie o braku kalendarza na kolejny semestr (FR-CAL-08), procedura cykliczna w 07 |
| R-04 | Degra rozwija rozkład spersonalizowany i pokrywa nasze wyróżniki | nis. | śr. | Skupienie na korektach, notatkach, kalendarzu z korektami i informowaniu o zmianach; tego degra nie oferuje |
| R-05 | Administrator degry lub uczelnia zgłasza zastrzeżenia albo blokuje automatyczne pobieranie | nis. | wys. | Umiarkowana częstotliwość (NFR-EXT-01), User-Agent z linkiem do repozytorium (kontakt możliwy), brak komercji, wyraźna informacja „nieoficjalne”; przy zgłoszeniu: kontakt i dostosowanie |
| R-06 | Utrata kont przez użytkowników (wyczyszczona przeglądarka, brak kodu) | śr. | nis. | Ciasteczko serwerowe zamiast localStorage, przypomnienie o kodzie, parowanie urządzeń; passkey w backlogu |
| R-07 | Nadużycia: boty tworzące konta, zalewanie danymi | nis. | śr. | Konto dopiero przy zapisie, rate limiting, limity, czyszczenie, ochrona Cloudflare; captcha (Turnstile) tylko w razie potrzeby |
| R-08 | Błędy stref czasowych / zmiany czasu w `.ics` | śr. | śr. | Czas lokalny + `TZID`, testy tygodni DST, testy ręczne w 3 klientach |
| R-09 | Wyciek bazy danych | nis. | śr. | Tylko hashe sekretów, brak danych osobowych, brak otwartych portów (Tunnel), szyfrowane kopie |
| R-10 | Jedna osoba w projekcie: przestoje, utrata wiedzy | śr. | śr. | Dokumentacja, ADR, automatyzacja wdrożeń i kopii, testy jako dokumentacja zachowania |
| R-11 | Zakres rośnie szybciej niż możliwości realizacji | wys. | śr. | Priorytety MoSCoW, wydania po każdym etapie, backlog dla pomysłów spoza zakresu |
| R-12 | Oracle odbiera bezczynną maszynę Always Free albo blokuje konto | nis. | wys. | Kopie w R2 (poza Oracle), skrypt odtworzenia VM < 1 h (NFR-REL-07), brak usług specyficznych dla Oracle; przeniesienie na inny serwer tym samym skryptem |
| R-14 | Wspólna VM: PlanPB i druga aplikacja konkurują o pamięć i CPU albo jedna psuje drugą przy wdrożeniu | śr. | śr. | Osobne projekty Compose, limity zasobów kontenerów, wdrożenie dotyka tylko projektu `planpb` (T3.2); przy wzroście ruchu przeniesienie na osobny serwer |
| R-13 | Nazwa lub domena z „PB” sugeruje oficjalny serwis uczelni | nis. | śr. | Wyraźna informacja „nieoficjalny”, brak logo i identyfikacji wizualnej PB (NFR-EXT-04); przy zastrzeżeniach zmiana domeny (nazwa w kodzie jest w jednym miejscu konfiguracji). To ocena ryzyka, nie porada prawna |
