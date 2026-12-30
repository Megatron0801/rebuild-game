# RE:BUILD

Yıkılmış yerleşimleri parça parça hayata döndüren, savaşsız bir mobil oyun. Hedef platform: Android (Google Play).

## Durum

Oynanabilir prototipin kodu hazır ve Unity 6000.3.26f1 kütüphanelerine karşı derleniyor. Unity içinde henüz çalıştırılmadı: sahne ve materyaller `ProjectSetup` ile oluşturulacak, ardından play testi ve Android derlemesi yapılacak.

## Yapı

- `Assets/_Project/Scripts/Core`: görev, malzeme, geri dönüşüm, bina ve kayıt kuralları. Unity'ye bağımlı değildir.
- `Assets/_Project/Scripts/Game`: dünya, kamera, dokunma, ses, arayüz ve oyun akışı.
- `Assets/_Project/Editor`: sahneyi kuran `ProjectSetup` ve APK alan `AndroidBuild`.
- `Assets/_Project/Tests/PlayMode`: prototipi baştan sona oynayan test.
- `tests/Rebuild.Core.Tests`: bu kuralların testleri.

## Testleri çalıştırma

.NET 8 SDK ile:

```
dotnet test tests/Rebuild.Core.Tests
```

## Üçüncü taraf

Yazı tipi: Inter (SIL Open Font License 1.1). Sesler oyun açılırken kodla üretilir.
