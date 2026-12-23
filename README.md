# Evidence Portal - brzi početak

## Pokretanje

1. Instaliraj [.NET SDK 10](https://dotnet.microsoft.com/download). Provjera: `dotnet --list-sdks`.
2. U mapi projekta pokreni:

   ```powershell
   cd EvidencePortal.Api
   dotnet run --launch-profile http
   ```

3. Kad se u konzoli pojavi `Now listening on: http://localhost:5027`, otvori <http://localhost:5027> u pregledniku.

Aplikacija se zaustavlja s `Ctrl+C`.

Baza (`evidenceportal.db`) i mapa za datoteke (`uploads/`) nastaju same pri prvom pokretanju. Node.js i poseban poslužitelj baze nisu potrebni.

> Aplikaciju otvaraj preko adrese `http://localhost:5027`, a ne dvoklikom na `frontend/index.html`. Prijava ne radi kad se stranica otvori kao datoteka.

### AI provjera (neobavezno)

Kopiraj `EvidencePortal.Api/openai.example.json` u `openai.json` i upiši svoj OpenAI ključ u `ApiKey`. Promjena vrijedi bez ponovnog pokretanja. Bez ključa sve radi, samo bez AI provjere.

## Korištenje

1. **Registracija.** Klikni **Registrirajte se** i upiši naziv tvrtke, OIB i lozinku (najmanje 8 znakova). Za isprobavanje možeš koristiti izmišljeni OIB s ispravnom kontrolnom znamenkom, npr. `12345678903`. Sljedeći put se prijavljuješ OIB-om i lozinkom.
2. **Nadzorna ploča.** Prikazuje koliko je obveza pokriveno i stanje po kategorijama:

   | Boja | Status | Značenje |
   |---|---|---|
   | zelena | Valjano | dokaz još vrijedi |
   | žuta | Uskoro ističe | dokaz vrijedi još najviše 30 dana |
   | crvena | Isteklo ili nedostaje | dokaz je zastario ili ga nema |

3. **Katalog zahtjeva.** Popis svih 14 obveza iz Zakona i Uredbe. Klik na obvezu otvara njezin opis, pravni izvor, prijedloge prihvatljivih dokaza i već priložene dokaze.
4. **Dodavanje dokaza.** Na stranici obveze ili na stranici **Dokazi** odaberi vrstu dokaza i ispuni obrazac. Datum dokaza određuje do kada dokaz vrijedi (najčešće 12 mjeseci).

   | Vrsta | Što se unosi |
   |---|---|
   | Dokument | datoteka (.pdf, .docx, .xlsx…) |
   | Snimka zaslona | slika |
   | Konfiguracija | datoteka ili zalijepljeni tekst |
   | Poveznica | URL |
   | Atestacijska bilješka | tekst |

5. **AI provjera.** Ako je uključena, nakon spremanja AI procijeni odgovara li dokaz odabranoj obvezi. U tablici se pojavljuje oznaka, npr. „AI: pokriva“ ili „AI: → BCP-01“ kad AI misli da dokaz spada pod drugu obvezu. Klik na oznaku prikazuje obrazloženje. Procjena je samo savjet i ne mijenja status.
6. **Izvoz za reviziju.** Odaberi obveze i klikni **Generiraj ZIP**. Paket sadrži datoteke dokaza, `manifest.json` i `index.html` s pregledom koji se otvara u pregledniku.
7. **Odjava.** Gumb **Odjava** nalazi se u dnu bočnog izbornika. Svaka tvrtka vidi samo svoje dokaze.
