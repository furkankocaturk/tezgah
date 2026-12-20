# Proje Rampası

Proje Rampası Windows’ta proje, program, klasör, dosya ve bağlantıları aynı listeden açar. Türkçe çalışır. Kurulum gerektirmez.

## Kullanım

1. **ProjeRampasi.exe** dosyasına Dosya Gezgini’nde çift tıkla.
2. Masaüstünde bulunan projeler listelenir. **Başlat** seçilen projenin etkin hedeflerini birlikte açar. Sağdaki **Aç** düğmeleri hedefleri ayrı çalıştırır.
3. **Düzenle** ile proje editörünü, varsa test adresini ve Başlat düğmesinin hangi hedefleri çalıştıracağını seç.
4. **Kayıt ekle** ile kendi programını, kısayolunu, klasörünü, dosyanı veya web bağlantını ekle. Bir program için başlangıç argümanı ve çalışma klasörü de girebilirsin.
5. **Ayarlar** içinden temayı, vurgu rengini, liste yoğunluğunu, sıralamayı, varsayılan editörü ve taranacak klasörleri değiştir.

Listede **Enter** veya çift tıklama seçilen kaydı açar. **Ctrl+F** aramaya, **Ctrl+N** yeni kayda gider. Soldaki **Son açılanlar** görünümü daha önce açtığın kayıtları en yeniden eskiye sıralar. Kayıtlara grup adı verip soldaki gruplardan süzebilirsin.

Otomatik keşif seçili klasörlerin bir alt düzeyinde yaygın proje dosyalarını arar. Yeni profilde Masaüstü ve varsa Masaüstü’ndeki `Projeler` klasörü taranır. Mevcut profilin tarama klasörleri korunur ve **Ayarlar** bölümünden düzenlenebilir. Uygulama, bulduğu yerel ASP.NET adreslerini gösterir. Diğer test adreslerini elle ekleyebilirsin. Test sunucusunu kendi komutuyla çalıştır, Proje Rampası verilen adresi tarayıcıya açar.

Proje editörü normalde proje klasörünü argüman olarak alır. Editör için kendi argümanlarını yazarsan, klasörün eklenmesini istediğin konumda **{klasör}** kullan. Yönetici hakları gerektiğinde Windows standart onayını kendi gösterir.

Kayıtlar ve ayarlar **%LOCALAPPDATA%\Tezgah\profil.json** dosyasında saklanır. Her kayıtta önceki profil **profil.json.bak** olarak tutulur. Farklı bir Windows hesabına taşımak için Proje Rampası kapalıyken profil dosyasını aynı konuma kopyala.

## Derleme

Windows PowerShell’de proje klasöründen çalıştır:

~~~powershell
.\build.ps1
~~~

Derleme Windows’un .NET Framework derleyicisini ve WPF’yi kullanır. Ek NuGet paketi gerekmez.
