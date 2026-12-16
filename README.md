# Tobi Ofis

Tobi, Windows masaüstünde dolaşan, pencere kenarlarına zıplayan ve simgeleri raflara taşıyan bir masaüstü kedisi. Uygulama C# ve Windows Forms ile yazıldı. .NET Framework 4.8 kullanır.

## Derleme

Visual Studio 2022 için **.NET masaüstü geliştirme** bileşeni ve **.NET Framework 4.8** hedefleme paketi gerekir. NuGet bağımlılığı yoktur.

1. [Tobi-Ofis.csproj](Tobi-Ofis.csproj) dosyasını aç.
2. **Release** ve **Any CPU** seçerek projeyi derle.
3. Çalışan başka bir Tobi varsa panelinden çık. Ardından bin\Release\Tobi-Ofis.exe dosyasını aç.

Görseller, sesler ve duvar kâğıdı EXE içine gömülür. Alternatif olarak [build.ps1](Kaynak/build.ps1) betiği Windows ile gelen C# derleyicisini kullanır ve proje köküne Tobi-Ofis.exe yazar.

## Hızlı test

Derledikten sonra proje kökünde PowerShell ile çalıştır. Test başarıyla tamamlandığında çıkış kodu 0 olur.

~~~powershell
$test = Start-Process -FilePath .\bin\Release\Tobi-Ofis.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
~~~

## Masaüstü

Tobi’ye çift tıklayarak paneli aç. **Rafları önizle** seçeneğiyle düzeni kontrol edebilirsin. **Bu Bilgisayar’ı masaya koy** yerleşik Windows simgesini görünür yapar ve yerleşimi uygular. Düzenleme sırasında Windows duvar kâğıdı değişir, otomatik sıralama ve ızgaraya hizalama kapanır. **Son düzeni geri al** simge konumlarını ve hizalama ayarlarını geri yükler. Duvar kâğıdı Windows Kişiselleştirme ayarlarından ayrıca değiştirilir.

[Kaynak/Shelves.cs](Kaynak/Shelves.cs) rafları ve simge gruplarını, [Kaynak/Office.cs](Kaynak/Office.cs) duvar kâğıdını, [Kaynak/Shell.cs](Kaynak/Shell.cs) Explorer etkileşimlerini yönetir. Ayrıntılar [Beni-Oku.txt](Beni-Oku.txt) dosyasında.

Duvar kâğıdı [AutoCAD Shelf and Desk](https://blog.miragestudio7.com/autocad-wallpaper-to-get-you-organized/3456/) çiziminden uyarlandı.
