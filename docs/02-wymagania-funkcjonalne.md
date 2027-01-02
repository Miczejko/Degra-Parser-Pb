# 2. Wymagania funkcjonalne

Priorytety (MoSCoW): **M**: must, bez tego nie wydajemy; **S**: should, ważne, ale można wydać bez;
**C**: could, jeśli starczy czasu; **W**: won't now, backlog.

Kolumna „Etap” odwołuje się do kamieni milowych z [07-plan-prac.md](07-plan-prac.md).

## 2.1 Synchronizacja planów (FR-SYN)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-SYN-01 | System sam ustala listę PDF-ów planów z degry (studia stacjonarne) i pobiera je co ustalony interwał (domyślnie 15 min, maks. 30 min). Synchronizowane są tylko kierunki z listy w konfiguracji (na start `INF1` i `INF2`; później ewentualnie `IE1`, `MS1`, `MS2`, `DS1`, `CYB1`); dodanie kierunku = zmiana konfiguracji | M | M1 |
| FR-SYN-02 | PDF jest parsowany tylko wtedy, gdy zmienił się jego hash SHA-256 (istnieje) | M | gotowe |
| FR-SYN-03 | Wynik parsowania jest odrzucany (zostaje ostatnia dobra wersja), jeśli: parser rzucił wyjątek, zwrócił 0 zajęć albo w porównaniu z poprzednią wersją zniknęło > 30% zajęć (nie dotyczy pierwszej zmiany po rozpoczęciu nowego semestru). Zdarzenie jest logowane jako ostrzeżenie | M | M1 |
| FR-SYN-04 | Parser zamienia oznaczenia tygodni na pole `WeekPattern`: blok pełny → `Every`, trójkątne pole → `WeekI` albo `WeekII`; pole z jednym trójkątem to zajęcia tylko w tym tygodniu. Domyślnie lewy górny trójkąt = tydzień I; przypisanie można zmienić w konfiguracji, globalnie i dla pojedynczego kierunku | M | M1 |
| FR-SYN-05 | Parser zwraca dzień tygodnia jako wartość liczbową / enum, a nie polski napis | M | M1 |
| FR-SYN-06 | Endpoint stanu synchronizacji zwraca czas ostatniej udanej synchronizacji i liczbę błędów z ostatniej rundy | S | M1 |
| FR-SYN-07 | Źródło PDF-a jest opisane metadanymi: rodzaj studiów, kierunek, semestr (do wyboru planu w UI) | M | M1 |

Kryteria akceptacji:

- **FR-SYN-01**: nowy kierunek opublikowany na degrze pojawia się w aplikacji bez zmiany konfiguracji; usunięty
  z degry plan nie jest kasowany, tylko oznaczony jako nieaktywny.
- **FR-SYN-03**: test z PDF-em, z którego „zniknęło” 50% zajęć, kończy się brakiem zmiany w bazie i wpisem w logu.

## 2.2 Kalendarz akademicki (FR-CAL)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-CAL-01 | System przechowuje dla semestru: datę początku i końca, dni wolne i typ tygodnia (I, II, I/II, X). Tydzień X oznacza brak zajęć: wszystkie jego dni są wolne. W tygodniu I/II odbywają się zajęcia obu typów tygodni (Q-14). Zamiany dni („środa wg planu piątkowego”) są poza zakresem (Q-14) | M | M1 |
| FR-CAL-02 | Kalendarz semestru jest przepisywany z obrazka na stronie głównej degry (`rozklad.php?page=st`) do pliku JSON w repozytorium i wczytywany do bazy przy starcie aplikacji (idempotentnie) | M | M1 |
| FR-CAL-03 | Typ tygodnia jest zapisany jawnie dla każdego tygodnia, nie wyliczany wzorem (kalendarz zawiera nieregularności, np. tygodnie I/II i X) | M | M1 |
| FR-CAL-04 | Gdy dla danego okresu nie ma kalendarza, UI pokazuje szablon tygodniowy bez dat z komunikatem | S | M2 |
| FR-CAL-05 | Kalendarz jest dostępny przez API (dla frontu i do weryfikacji) | M | M1 |
| FR-CAL-06 | Każdy semestr ma inny kalendarz, więc obrazek trzeba odczytać co semestr. Narzędzie CLI odczytuje obrazek na podstawie kolorów komórek i daty pierwszego dnia semestru i generuje plik JSON do sprawdzenia i ewentualnej poprawki | S | M1 |
| FR-CAL-07 | Podgląd kalendarza w tym samym układzie co obrazek uczelni (wiersze = dni, kolumny = tygodnie, kolory typów tygodni), do porównania z oryginałem przy review | S | M1 |
| FR-CAL-08 | Gdy do końca semestru w bazie zostało 7 dni lub mniej (także po jego zakończeniu), a nie ma kalendarza następnego semestru, `/health/sync` zgłasza ostrzeżenie | S | M1 |

## 2.3 Plan spersonalizowany (FR-PLAN)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-PLAN-01 | Użytkownik wybiera plan (rodzaj studiów, kierunek, semestr) | M | M2 |
| FR-PLAN-02 | Użytkownik wybiera swoje grupy na podstawie hierarchii grup z PDF-a (np. Ćw 1 → Ps 1/Ps 2). Zajęcia dla wszystkich (wykłady) są pokazywane zawsze | M | M2 |
| FR-PLAN-03 | Użytkownik może ukryć wybrane przedmioty (np. nieobierane obieralne) | S | M2 |
| FR-PLAN-04 | Wybór jest zapamiętany: bez konta w przeglądarce, z kontem na serwerze | M | M2 / M5 |
| FR-PLAN-05 | Konfigurację (plan + grupy + ukryte przedmioty) można udostępnić linkiem | C | M9 |
| FR-PLAN-06 | Widok tygodnia z konkretnymi datami, nawigacja do poprzedniego / następnego tygodnia i powrót do bieżącego | M | M2 |
| FR-PLAN-07 | Widok „teraz / następne”: trwające zajęcia, następne zajęcia (godzina, sala, czas do rozpoczęcia), pozostałe dzisiaj | S | M2 |
| FR-PLAN-08 | Terminy niepewne (zajęcia oznaczone w PDF-ie jako tydzień I lub II, bez reguły użytkownika) są wyróżnione wizualnie | S | M6 |
| FR-PLAN-09 | Szczegóły zajęć: pełna nazwa, skrót, typ, sala, prowadzący, grupa, godziny, notatki | M | M2 |
| FR-PLAN-10 | Dni wolne są widoczne w widoku tygodnia (z etykietą, np. „Przerwa świąteczna”) | M | M2 |

Kryteria akceptacji:

- **FR-PLAN-02**: wybór Ps 2 automatycznie obejmuje nadrzędną grupę Ćw 1 (według `GroupNode.Parent/Children`).
- **FR-PLAN-06**: w tygodniu I/II wyświetlają się zajęcia z obu typów tygodni (I i II);
  tydzień X wyświetla się jako tydzień wolny, a nie pusty.

## 2.4 Zmiany w planie (FR-CHG)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-CHG-01 | Przy nowej wersji planu system dopasowuje zajęcia stare ↔ nowe po kluczu zajęć i klasyfikuje je jako: bez zmian, przesunięte, nowe, usunięte | M | M4 |
| FR-CHG-02 | Wykryte zmiany są zapisywane w historii zmian planu | M | M4 |
| FR-CHG-03 | Użytkownik widzi listę zmian dotyczących jego grup od ostatniej wizyty (baner + szczegóły) | S | M4 |
| FR-CHG-04 | Strona historii zmian planu | C | M4 |
| FR-CHG-05 | Powiadomienia poza aplikacją (Web Push, webhook Discord) | W | backlog |

Kryteria akceptacji:

- **FR-CHG-01**: dla zajęć z tym samym kluczem występujących kilka razy w tygodniu parowanie wybiera najbliższy
  termin (najpierw ten sam dzień, potem najmniejsza różnica czasu); wynik jest deterministyczny.

## 2.5 Konto anonimowe (FR-ACC)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-ACC-01 | Wszystkie funkcje odczytu (plan, widoki, jednorazowy eksport `.ics`) działają bez konta | M | M2 |
| FR-ACC-02 | Konto jest tworzone przy pierwszej akcji wymagającej zapisu (notatka, reguła, subskrypcja kalendarza). Nie zbieramy e-maila, imienia ani hasła | M | M5 |
| FR-ACC-03 | Przy utworzeniu konta generowany jest kod odzyskiwania, pokazany raz, z opcjami: kopiuj, pobierz plik, kod QR. Opcja „Przypomnij później” | M | M5 |
| FR-ACC-04 | Zalogowany użytkownik może w każdej chwili wygenerować nowy kod odzyskiwania (stary traci ważność) | M | M5 |
| FR-ACC-05 | Odzyskanie konta kodem odzyskiwania na dowolnym urządzeniu | M | M5 |
| FR-ACC-06 | Parowanie urządzenia: zalogowane urządzenie generuje kod jednorazowy ważny 10 min (QR + kod tekstowy), nowe urządzenie po jego wpisaniu dostaje własną sesję | M | M5 |
| FR-ACC-07 | Lista zalogowanych urządzeń (nazwa przeglądarki/systemu, ostatnia aktywność) z możliwością wylogowania każdego | S | M5 |
| FR-ACC-08 | Wylogowanie bieżącego urządzenia | M | M5 |
| FR-ACC-09 | Usunięcie konta wraz ze wszystkimi danymi (z potwierdzeniem) | M | M5 |
| FR-ACC-10 | Eksport wszystkich danych użytkownika do pliku JSON | S | M5 |
| FR-ACC-11 | Dopóki kod odzyskiwania nie został potwierdzony jako zapisany, widoczny jest dyskretny baner przypominający | S | M5 |
| FR-ACC-12 | Logowanie passkey (WebAuthn) jako dodatkowa metoda | W | backlog |

## 2.6 Notatki i korekty terminów (FR-NOTE)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-NOTE-01 | Użytkownik dodaje wpis do konkretnego terminu zajęć (klucz zajęć + data + godzina) | M | M6 |
| FR-NOTE-02 | Rodzaje wpisu: notatka, kolokwium/egzamin, odwołane, przeniesione (nowa data, godzina, opcjonalnie sala) | M | M6 |
| FR-NOTE-03 | Wpis do samego dnia, bez zajęć (np. „dzień rektorski”, „termin oddania projektu”) | S | M6 |
| FR-NOTE-04 | Edycja i usuwanie wpisów | M | M6 |
| FR-NOTE-05 | Przy zmianie planu wpisy z datą **≥ dzień synchronizacji** dla przesuniętych zajęć są przenoszone na termin z tego samego tygodnia w nowym dniu i godzinie. Wpisy z przeszłości pozostają bez zmian | M | M6 |
| FR-NOTE-06 | Gdy termin docelowy nie istnieje (dzień wolny, tydzień wykluczony przez typ tygodnia lub regułę), wpis dostaje status „do sprawdzenia” i użytkownik wybiera nowy termin lub usuwa wpis | M | M6 |
| FR-NOTE-07 | Gdy zajęcia znikną z planu, ich wpisy są oznaczane jako usunięte i trwale kasowane po 14 dniach. Jeśli zajęcia wrócą w tym czasie, wpisy są przywracane | M | M6 |
| FR-NOTE-08 | Użytkownik dostaje komunikat o każdym przeniesieniu lub oznaczeniu wpisu (powiązany z FR-CHG-03) | M | M6 |
| FR-NOTE-09 | Termin odwołany jest pokazywany jako przekreślony; przeniesiony w nowym miejscu, z adnotacją o pierwotnym terminie | M | M6 |

Kryteria akceptacji:

- **FR-NOTE-05**: notatka „kolokwium” na wtorek 17.11 11:00, zajęcia przesunięte na czwartek 8:30 →
  po synchronizacji notatka dotyczy czwartku 19.11 8:30, użytkownik widzi komunikat. Notatka z 6.10 (przeszłość)
  nadal dotyczy 6.10.

## 2.7 Reguły serii (FR-RULE)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-RULE-01 | Użytkownik ustawia dla zajęć regułę: co tydzień / tylko tygodnie I / tylko tygodnie II / wybrane daty, z opcjonalnym zakresem od–do | M | M6 |
| FR-RULE-02 | Edytor terminów: mini-kalendarz semestru z zaznaczonymi terminami, klikanie dodaje/usuwa daty, szybkie przyciski wzorców | S | M6 |
| FR-RULE-03 | Pierwszeństwo: korekta pojedynczego terminu > reguła serii > wzorzec z PDF-a | M | M6 |
| FR-RULE-04 | Reguły i korekty współdzielone w grupie (np. ustawiane przez starostę), z możliwością nadpisania prywatnie | W | backlog |

Reguły serii nie są przenoszone przy zmianie dnia zajęć: opisują zakres dat, a nie dzień tygodnia.
Wyjątek: reguła typu „wybrane daty”. Jej daty są przesuwane jak wpisy z FR-NOTE-05.

## 2.8 Kalendarz zewnętrzny (FR-ICS)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-ICS-01 | Jednorazowe pobranie pliku `.ics` dla wybranego planu i grup, z wyborem okresu: N tygodni od dziś (1–20) lub do końca semestru. Działa bez konta | M | M7 |
| FR-ICS-02 | Subskrypcja kalendarza: URL `webcal://…/cal/{token}.ics` aktualizowany przez aplikację kalendarza. Wymaga konta | M | M7 |
| FR-ICS-03 | Token subskrypcji jest osobny od sesji, tylko do odczytu, i można go wygenerować na nowo (stary przestaje działać) | M | M7 |
| FR-ICS-04 | Kalendarz zawiera terminy po zastosowaniu kalendarza akademickiego, reguł i korekt; notatki są w opisie wydarzenia | M | M7 |
| FR-ICS-05 | Każdy termin ma stabilny UID oparty na pierwotnym terminie, dzięki czemu przeniesienie aktualizuje wydarzenie zamiast tworzyć nowe | M | M7 |
| FR-ICS-06 | Opcja: terminy odwołane są pomijane (domyślnie) albo widoczne z prefiksem „[ODWOŁANE]” | C | M7 |
| FR-ICS-07 | Instrukcja dodania subskrypcji na iPhonie, Androidzie (Google Calendar) i w Outlooku | S | M7 |

## 2.9 Nauczyciele (FR-TCH)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-TCH-01 | System raz na dobę pobiera z degry listę nauczycieli (ID degry, imię i nazwisko) oraz ich plany i konsultacje | S | M8 |
| FR-TCH-02 | Nazwisko prowadzącego z PDF-a jest dopasowywane do nauczyciela z degry (np. `A. Borowska` i `dr inż. Anna Borowska` → ta sama osoba) | S | M8 |
| FR-TCH-03 | W szczegółach zajęć prowadzący jest linkiem do jego planu na degrze | S | M8 |
| FR-TCH-04 | W szczegółach zajęć widoczne są terminy konsultacji prowadzącego | S | M8 |
| FR-TCH-05 | Gdy dopasowanie jest niejednoznaczne (np. dwie osoby o tym samym nazwisku i inicjale), system nie zgaduje: pokazuje nazwę z PDF-a bez linku | S | M8 |

## 2.10 Aplikacja (FR-APP)

| ID | Wymaganie | Prio | Etap |
|---|---|---|---|
| FR-APP-01 | Strona „Prywatność”: jakie dane są zbierane, jak długo przechowywane, jak je usunąć | M | M5 |
| FR-APP-02 | Aplikacja jest instalowalna jako PWA (manifest, ikony, service worker) | S | M9 |
| FR-APP-03 | Ostatnio pobrany plan jest dostępny do odczytu offline | C | M9 |
| FR-APP-04 | Tryb ciemny zgodny z ustawieniem systemu | C | M9 |
| FR-APP-05 | Informacja o czasie ostatniej aktualizacji planu i link do oryginalnego PDF-a na degrze | M | M2 |
| FR-APP-06 | Link do „Znajdź wolną salę” na degrze (zamiast własnej funkcji) | C | M9 |
