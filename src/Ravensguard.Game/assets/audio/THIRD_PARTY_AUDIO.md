# Third-party audio

Every audio file under `assets/audio/` has one row below (audio spec 3.6, D3: libraries only, CC0 or royalty-free; D4: ambient and minimal music). CI (`LicenceManifest.Validate`, test AU-8) fails on a file without a row, a row without a source or an author, or a licence that is not one of `CC0`, `royalty-free` or `commissioned` (a commissioned row names the file of its terms in the last column). A licence still to be filled in is written `TBD` and fails the check, so a file cannot ship before it is settled.

Paths are relative to `assets/audio/`, forward slashes. Ogg Vorbis quality 6, 48 kHz; music and ambience at -16 LUFS integrated, true peak -1 dBTP or lower (P8-AU-2).

Until the files arrive nothing ships here: the engine plays tones it generates at run time (`PlaceholderTones`), which are not files and need no row.

| file | source | author | licence | terms |
|---|---|---|---|---|
