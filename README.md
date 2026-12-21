# Linguibuddy

## Baza danych

Aplikacja może działać na czterech bazach o tej samej funkcjonalności. Wybór jest w Ustawieniach i zaczyna obowiązywać po ponownym uruchomieniu. Każda baza przechowuje własne dane.

- **SQLite** — baza relacyjna, domyślna. Plik `database.db` w katalogu danych aplikacji.
- **PostgreSQL** — baza obiektowo-relacyjna. Używa typów `ENUM`, kolumn `JSONB` (`GameStatistics`, `SavedWordData`) i tablic `text[]` dla synonimów i antonimów.
- **BTDB ObjectDB** — baza obiektowa. Kolekcje, fiszki i słownik są obiektami z zagnieżdżonymi dokumentami, kluczami głównymi i dodatkowymi oraz transakcjami. Katalog `objectdb` w danych aplikacji.
- **MongoDB** — baza dokumentowa. Kolekcje odpowiadają diagramowi NoSQL, a fiszka, statystyki gier i znaczenia słownika są dokumentami osadzonymi. Ranking korzysta z agregacji, a wyszukiwanie słów z indeksów.

Domyślne połączenia lokalne są w `Linguibuddy/database.settings.json`. Można je nadpisać zmiennymi `LINGUIBUDDY_POSTGRES`, `LINGUIBUDDY_MONGO` i `LINGUIBUDDY_MONGO_DATABASE`.

PostgreSQL i MongoDB muszą być zainstalowane. Sam instalator nie wystarczy, jeśli usługa nie działa albo logowanie nie zgadza się z `database.settings.json`. Przy starcie aplikacja najpierw próbuje połączyć się z `127.0.0.1`. Gdy to połączenie działa, korzysta z istniejącego serwera. Gdy port jest wolny albo serwer odrzuca login `linguibuddy`, aplikacja uruchamia własną instancję w katalogu danych (`postgres-data` albo `mongo-data`), zakłada użytkownika i bazę z pliku ustawień i łączy się z nią. `pg_ctl`, `initdb` i `mongod` muszą być na PATH albo w standardowym katalogu instalacji, na Windows także w `Program Files`. Jeśli programów nie ma, aplikacja wraca do SQLite i pokazuje ostrzeżenie w ustawieniach.

Ręczne uruchomienie, gdy wolisz usługę systemową z tym samym loginem:

```bash
# PostgreSQL: użytkownik linguibuddy, hasło linguibuddy, baza linguibuddy
sudo service postgresql start
# MongoDB
sudo service mongod start
```

Na Windows te same serwery to usługi `postgresql-x64-…` i `MongoDB`. Jeśli usługa PostgreSQL działa na koncie `postgres` z innym hasłem, aplikacja i tak uruchomi własną instancję, o ile znajdzie `pg_ctl` i `initdb`.

## Użyte zasoby i ich licencje

- GitHub Models – **GPT-4.1-mini** (warunki API GitHub/OpenAI) – [GitHub Models](https://docs.github.com/en/github-models)
- Pexels API – **bezpłatne API / Pexels License** – [Pexels API](https://www.pexels.com/license/)
- Free Dictionary API – **darmowy publiczny API (open/free licence)** – [Free Dictionary API](https://dictionaryapi.dev/)
- DeepL API – **DeepL API Terms and Conditions** (wymaga klucza API, warunki DeepL) – [DeepL API](https://www.deepl.com/en/pro-license)
- Hangman images – **zasoby graficzne od Oligalma, CC BY-SA 4.0** – [Hangman Images](https://www.oligalma.com/en/downloads/images/hangman)
- Ikony – **open-source (Google fonts)** – [Google Fonts](https://developers.google.com/fonts/faq)
