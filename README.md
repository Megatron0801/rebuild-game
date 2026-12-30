# RE:BUILD

Yıkılmış yerleşimleri parça parça hayata döndüren, savaşsız bir mobil oyun. Hedef platform: Android (Google Play).

## Durum

Şu an depoda yalnızca Unity'den bağımsız oyun mantığı ve testleri var. Unity sahnesi, görseller, sesler ve Android derlemesi henüz eklenmedi.

## Yapı

- `Assets/_Project/Scripts/Core`: görev, malzeme, geri dönüşüm, bina ve kayıt kuralları. Unity'ye bağımlı değildir.
- `tests/Rebuild.Core.Tests`: bu kuralların testleri.

## Testleri çalıştırma

.NET 8 SDK ile:

```
dotnet test tests/Rebuild.Core.Tests
```
