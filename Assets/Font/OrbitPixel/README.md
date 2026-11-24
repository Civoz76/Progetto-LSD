# Orbit Pixel

Font originale per Circles vs Aliens, disegnato su griglia: maiuscole 5×7, minuscole con altezza x di 5 pixel, passo fisso di 6 pixel. Gli accenti e i discendenti usano spazio aggiuntivo. 130 caratteri: ASCII stampabile, accenti italiani (anche maiuscoli), virgolette tipografiche, euro, moltiplicazione e frecce.

## File da usare

- **OrbitPixel-Bitmap.asset**: assegnare al campo Font Asset di TextMeshPro. È un asset statico con atlante bitmap originale; non serve generare un SDF.
- **OrbitPixel-Bitmap.mat**: materiale TextMeshPro/Mobile/Bitmap, senza contorno o bagliore.
- **OrbitPixel-Regular.ttf**: font TrueType utilizzabile anche fuori da Unity. La conversione conserva i contorni rettangolari dei pixel.
- **OrbitPixel-Atlas.png**: atlante 128×128 trasparente, filtro Point, senza mipmap o compressione.
- **glyphs.json**: matrici dei glifi per ispezione. La sorgente modificabile e il generatore sono in ArtPreviews/PixelFont/build_font.py.

## Dimensioni nitide

Disattivare Auto Size e usare lo stile Normal, senza simulare grassetto o corsivo. Con un Canvas di riferimento largo 270 unità, Font Size 10 corrisponde a celle da 1 pixel logico e maiuscole alte 7 pixel; 20 corrisponde a celle da 2 pixel. Con un riferimento largo 1080, usare rispettivamente 40 e 80 per ottenere la stessa proporzione sul campo da 270 pixel. L'effettiva nitidezza dipende anche dalla scala finale del Canvas e dall'allineamento delle posizioni.

Il carattere 0 è barrato; O è vuota; I ha due barre; 1 ha l'attacco obliquo. Tutti i caratteri hanno avanzamento uguale: niente kerning, cifre stabili nel timer e nel punteggio.

Nessun testo della scena è stato sostituito automaticamente. Le prove visive sono in ArtPreviews/PixelFont. Il TTF è stato riaperto e controllato per copertura, metriche e griglia; è stato inoltre caricato e renderizzato tramite Windows. La resa del nuovo asset TMP va verificata nella scena alla scala scelta.
