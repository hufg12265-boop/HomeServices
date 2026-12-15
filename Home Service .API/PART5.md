# Part 5: البحث الموحد + الخدمات الشائعة + مساعد الذكاء الاصطناعي + نسيت كلمة السر

مفيش تعديل على الـ database ومفيش scaffold في الجزء ده.

1) وقّف الـ API (Ctrl+C).

2) من الـ Terminal داخل فولدر المشروع (المسار فيه "Home Service .API\Home Service .API>"):

   Expand-Archive -Path "$HOME\Downloads\HomeServices_Part5.zip" -DestinationPath . -Force
   dotnet build
   dotnet run --urls "http://0.0.0.0:5282"

3) اختياري: تفعيل الذكاء الاصطناعي الحقيقي (من غيره المساعد بيشتغل بكلمات مفتاحية):

   dotnet user-secrets set "Anthropic:ApiKey" "<مفتاحك>"

4) اختياري: إرسال الإيميل الحقيقي لنسيت كلمة السر (من غيره الكود بيرجع في الرد وقت التطوير):

   dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
   dotnet user-secrets set "Smtp:User" "your-email@gmail.com"
   dotnet user-secrets set "Smtp:Password" "<App Password>"

5) ارفعه:

   git add .
   git commit -m "Add unified search, popular services, AI assistant and forgot password"
   git push
