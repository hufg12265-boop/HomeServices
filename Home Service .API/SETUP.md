# خطوات التشغيل (Part 1: Auth + Categories + Provider + Admin)

اعمل الخطوات بالترتيب. ماتنسخش ملفات الـ zip إلا بعد خطوة الـ scaffold.

1) إنشاء المشروع
   dotnet new webapi -n HomeServices.Api --use-controllers --no-openapi
   cd HomeServices.Api

2) الـ packages
   dotnet add package Microsoft.EntityFrameworkCore.SqlServer
   dotnet add package Microsoft.EntityFrameworkCore.Design
   dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
   dotnet add package Swashbuckle.AspNetCore --version 6.9.0
   dotnet tool install --global dotnet-ef

3) توليد الـ Models والـ DbContext من الـ database
   dotnet ef dbcontext scaffold "Server=localhost\MSSQLSERVER02;Database=HomeServicesDb;Trusted_Connection=True;TrustServerCertificate=True" Microsoft.EntityFrameworkCore.SqlServer --output-dir Models --context-dir Data --context AppDbContext --no-onconfiguring --force

4) امسح ملفات التيمبلت: Controllers/WeatherForecastController.cs و WeatherForecast.cs

5) انسخ محتوى الـ zip فوق المشروع (وافق على استبدال Program.cs و appsettings.json)

6) الـ JWT key (سر، مش بيتحط في GitHub)
   dotnet user-secrets init
   dotnet user-secrets set "Jwt:Key" "ضع-هنا-نص-انجليزي-عشوائي-طويل-32-حرف-على-الاقل"

7) تشغيل
   dotnet run
   افتح: https://localhost:<port>/swagger

الأدمن الأول بيتعمل تلقائيًا: admin@homeservices.com / Admin@12345
(غيّره: dotnet user-secrets set "Seed:AdminPassword" "كلمة-جديدة" قبل أول تشغيل)

8) أول commit
   dotnet new gitignore
   git init
   git add .
   git commit -m "Add auth, categories, provider profile and admin approval"
