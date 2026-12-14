# Part 4: مطابقة الـ API مع تصميم الـ Flutter

الترتيب مهم. اعمل الخطوات واحدة واحدة.

1) وقّف الـ API (Ctrl+C).

2) افتح Part4_Schema.sql في SSMS، واختار HomeServicesDb، واضغط F5.
   المفروض يخلص من غير errors.

3) من الـ Terminal داخل فولدر المشروع (المسار فيه "Home Service .API\Home Service .API>")،
   ولّد الـ Models من جديد (سطر واحد):

   dotnet ef dbcontext scaffold "Server=localhost\MSSQLSERVER02;Database=HomeServicesDb;Trusted_Connection=True;TrustServerCertificate=True" Microsoft.EntityFrameworkCore.SqlServer --output-dir Models --context-dir Data --context AppDbContext --namespace HomeServices.Api.Models --context-namespace HomeServices.Api.Data --no-onconfiguring --force

   (لو ظهر error في الـ build هنا، ده لأن الكود الجديد لسه ما اتفكش. كمّل الخطوة 4 وجرّب الأمر تاني بعدها.)

4) فك الـ zip فوق المشروع:

   Expand-Archive -Path "$HOME\Downloads\HomeServices_Part4.zip" -DestinationPath . -Force

5) dotnet build
   dotnet run --urls "http://0.0.0.0:5282"

6) ضيف App_Data/ للـ .gitignore (من الفولدر الخارجي، فيه صور هوية، مش بتترفع على GitHub):

   "`nApp_Data/" | Add-Content ..\.gitignore
