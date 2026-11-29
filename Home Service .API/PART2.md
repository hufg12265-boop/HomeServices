# Part 2: خدمات المزود + الأسعار + المواعيد + البحث

من الـ Terminal (في فولدر المشروع اللي فيه ملف .csproj):

   cd "Home Service .API"
   Expand-Archive -Path "$HOME\Downloads\HomeServices_Part2.zip" -DestinationPath . -Force
   dotnet build
   dotnet run

مفيش packages جديدة. بعد ما تجرّب في Swagger:

   git add .
   git commit -m "Add provider services, prices, availability and search"
   git push
