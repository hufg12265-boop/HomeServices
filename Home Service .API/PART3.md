# Part 3: الحجز (Bookings)

من الـ Terminal في فولدر المشروع (اللي فيه ملف .csproj):

   cd "Home Service .API"
   Expand-Archive -Path "$HOME\Downloads\HomeServices_Part3.zip" -DestinationPath . -Force
   dotnet build
   dotnet run --urls "http://0.0.0.0:5282"

الـ zip بيستبدل Program.cs (فيه تعديل UseSqlOutputClause عشان الـ trigger).
مفيش packages جديدة.

   git add .
   git commit -m "Add bookings: create, accept, confirm, start, complete, cancel"
   git push
