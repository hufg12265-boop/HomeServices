# Home Services API: دليل ربط تطبيق Flutter

الإصدار 1.0 · 14 ديسمبر 2026 · الدليل بيربط كل شاشة في التصميم بالـ endpoint بتاعها. وصفحة Swagger على `/swagger` هي المرجع الحي لأي تفصيلة.

## 1. الأساسيات

- **Base URL:** `http://IP-اللابتوب:5282/api`. على Android Emulator استخدم `10.0.2.2` بدل الـ IP. وعلى موبايل حقيقي لازم يكون على نفس الـ Wi-Fi.
- **أندرويد:** ضيف `android:usesCleartextTraffic='true'` في تاج `<application>` جوه `AndroidManifest.xml`، لأن الاتصال بـ http مش https.
- **الصيغة:** JSON، وأسماء الحقول camelCase.
- **التوكن:** بعد login أو register ابعته في كل طلب: `Authorization: Bearer <token>`. صلاحيته 12 ساعة.
- **الأدوار:** `Customer` و`Provider` و`Admin`، ويرجع الدور في رد الدخول.
- **التواريخ:** `2026-12-20T10:00:00`، وتاريخ الميلاد `1999-05-20`، والأوقات `HH:mm`.

| الكود | المعنى |
| --- | --- |
| 400 | بيانات غلط (الرسالة في `message` أو في `errors`) |
| 401 | مفيش توكن أو التوكن منتهي |
| 403 | الدور مش مسموح له بالعملية |
| 404 | مش موجود |
| 409 | تعارض (تداخل حجز، حالة غلط، خارج المواعيد) |

شكل الخطأ: `{ message }` للأخطاء العادية، و`{ title, status, errors: { الحقل: [الرسائل] } }` لأخطاء التحقق. اعرض `message` للمستخدم.

```dart
final dio = Dio(BaseOptions(baseUrl: 'http://10.0.2.2:5282/api'));
dio.interceptors.add(InterceptorsWrapper(onRequest: (o, h) {
  if (token != null) o.headers['Authorization'] = 'Bearer $token';
  h.next(o);
}));
```

## 2. التسجيل والدخول والحساب

**Login:** `POST /auth/login` بـ `{'email': ..., 'password': ...}`. الرد: `{ token, expiresAt, userId, fullName, role }`. بيرجع 401 لو البيانات غلط، و403 لو الحساب موقوف.

**Create Account (شاشة التسجيل):** على خطوتين.

1. `POST /auth/register` بالحقول: `fullName` و`email` و`password` (6 حروف على الأقل) و`phoneNumber` و`dateOfBirth` و`address` و`role` (`Customer` أو `Provider`). الرد زي الدخول، فخزّن التوكن.
2. ارفع صورة البطاقة والفيش بالتوكن ده (مطلوبين لكل الحسابات):

```dart
final form = FormData.fromMap({
  'file': await MultipartFile.fromFile(path, filename: 'id.jpg'),
});
await dio.post('/users/me/documents/NationalId', data: form); // أو CriminalRecord
```

القواعد: صور JPG أو PNG أو WEBP حتى 5 MB، واسم الحقل `file`. و`GET /users/me/documents` يرجّع `{ complete, documents: [{ type, uploaded, uploadedAt }] }`.

المزود الجديد حالته `Pending` لحد ما الأدمن يوافق، ومش بيظهر للعملاء قبل كده.

**الحساب والإعدادات:**

- `GET /auth/me` يرجّع: `id` و`fullName` و`email` و`phoneNumber` و`dateOfBirth` و`address` و`role` و`language` و`notificationsEnabled` و`documentsComplete`، ولو مزود كمان `provider: { headline, isAvailable, verificationStatus, rejectionReason, experienceYears, averageRating, ratingsCount }`.
- `PUT /auth/me` (نافذة Edit Profile): `{'fullName': ..., 'phoneNumber': ..., 'address': ...}` والعنوان اختياري.
- `PUT /auth/me/settings`: `{'language': 'ar', 'notificationsEnabled': true}` واللغة `en` أو `ar`.

## 3. الرئيسية والتصنيفات

- `GET /categories` (عام، من غير توكن) يرجّع `[{ id, name, description }]`. الأيقونات والألوان بتتحدد في التطبيق حسب الاسم أو الـ id.
- بحث المزودين: `GET /providers?q=كلمة` بيدور في اسم المزود وعنوانه الوظيفي. والبحث الموحد للخدمات والمزودين لسه ما اتعملش.

## 4. قايمة المزودين (شاشة التصنيف والمفضلة)

`GET /providers?categoryId=1` (عام، ولو ابعت توكن العميل بيظهر `isFavorite` صح). الرد: `{ total, page, pageSize, items: [...] }`.

الباراميترز: `categoryId` و`bookingType` و`minPrice` و`maxPrice` و`minRating` و`q` و`sort` (`rating` أو `experience` أو `name`) و`page` و`pageSize` (الافتراضي 10 والأقصى 50). بيظهروا بس المزودين المعتمدين اللي زرار «متاح للطلبات» شغال عندهم.

| العنصر في الكارت | الحقل |
| --- | --- |
| الاسم | `fullName` |
| Private Family Driver | `headline` |
| 4.8 (76) | `averageRating` و`ratingsCount` |
| 10 yrs exp | `experienceYears` |
| القلب | `isFavorite` |
| 160 EGP / per hour | `startingPrice.price` و`startingPrice.bookingType` |
| N verified specialists | `total` |
| Book now | `services[].id` ده هو `providerServiceId` |

كل عنصر فيه كمان `userId` و`bio` و`isAvailable`، و`services: [{ id, title, description, categoryId, categoryName, prices: [{ bookingType, price }] }]`.

## 5. صفحة المزود وفورم الحجز

`GET /providers/{userId}` يرجّع `{ provider, availability: [{ dayOfWeek, startTime, endTime }], reviews: [{ rating, comment, createdAt }] }`، و`provider` بنفس شكل الكارت.

- **Choose duration:** من `services[].prices[]`. `Hourly` (Flexible) و`Monthly` (Long term) و`Yearly` (Annual). اعرض بس الأنواع الموجودة.
- **Quantity:** الحدود: ساعة من 1 لـ 24، يوم من 1 لـ 31، شهر من 1 لـ 24، سنة من 1 لـ 5.
- **Estimated total:** إما `السعر × الكمية` في التطبيق، أو `GET /bookings/quote?providerServiceId=2&bookingType=Hourly&quantity=3` ويرجّع `{ unitPrice, quantity, total }`.
- **المواعيد:** الحجز بالساعة لازم يبدأ وينتهي في نفس اليوم وجوه مواعيد شغل المزود (`dayOfWeek`: 0 الأحد ... 6 السبت). لو التوقيت خارجها بيرجع 409، فحدّد منتقي الوقت من `availability`.

## 6. إنشاء الحجز (Confirm Booking)

`POST /bookings` (للعميل فقط):

```dart
{
  'providerServiceId': 2,
  'bookingType': 'Hourly',
  'startDateTime': '2026-12-20T10:00:00', // التاريخ والوقت مع بعض
  'quantity': 3,
  'address': 'Nasr City, Cairo',
  'notes': 'اختياري',
}
```

السيرفر بيحسب وقت النهاية والإجمالي. الرد (لنافذة Booking Confirmed): `{ id, bookingCode, status, serviceTitle, categoryName, bookingType, quantity, unitPrice, startDateTime, endDateTime, totalPrice }`. وحالته `Pending` لحد ما المزود يقبل.

رسائل الأخطاء المتوقعة:

- 409: المزود مش متاح في الوقت ده (خارج المواعيد)، أو عنده حجز في نفس الفترة، أو مش بيستقبل طلبات حاليًا.
- 400: تاريخ البداية في الماضي، أو الكمية برا الحدود، أو مفيش سعر للنوع ده.

## 7. حجوزاتي (My Bookings)

`GET /bookings?status=Pending&page=1&pageSize=20`. الرد: `{ total, page, pageSize, items }`. كل عنصر: `id` و`bookingCode` (زي BK1001) و`status` و`bookingType` و`quantity` و`startDateTime` و`endDateTime` و`totalPrice` و`address` و`notes` و`categoryName` و`serviceTitle` و`customerName` و`providerName`.

- الفلاتر: الكل (من غير `status`) و`Pending` و`Confirmed` و`Completed` و`Cancelled`.
- **Cancel Booking:** `POST /bookings/{id}/cancel` بـ `{'reason': '...'}`، متاح وهو `Pending` أو `Confirmed`.
- التفاصيل: `GET /bookings/{id}` وفيها كمان `history: [{ status, note, changedAt, changedByUserId }]` و`cancellationReason`.

## 8. المفضلة

- `GET /favorites` يرجّع مصفوفة كروت مزودين بنفس شكل قايمة المزودين.
- القلب: `POST /favorites/{providerId}` للإضافة، و`DELETE /favorites/{providerId}` للحذف. الاتنين بيرجّعوا `{ isFavorite }`.

## 9. الإشعارات

- `GET /notifications` (أحدث 100) ويدعم `?unreadOnly=true` لعدّاد الجرس. كل عنصر: `id` و`title` و`message` و`type` و`isRead` و`createdAt`.
- `POST /notifications/{id}/read` و`POST /notifications/read-all`.
- مفيش Push حقيقي لسه، فاعمل تحديث لما الشاشة تتفتح أو كل فترة.

## 10. شاشات المزود

**Provider Dashboard:** `GET /providers/me/dashboard` يرجّع `fullName` و`headline` و`verificationStatus` و`isAvailable` و`pendingRequests` و`completedBookings` و`earnings` (مجموع الحجوزات المنتهية) و`requests`، وكل طلب: `id` و`bookingCode` و`status` و`categoryName` و`customerName` و`address` و`startDateTime` و`endDateTime` و`quantity` و`bookingType` و`totalPrice`.

| الزرار | الـ endpoint |
| --- | --- |
| Available for new requests | `PUT /providers/me/status` بـ `{'isAvailable': true}` |
| Accept | `POST /bookings/{id}/accept` والحالة تبقى `Confirmed` |
| Decline | `POST /bookings/{id}/reject` بـ `{'reason': '...'}` |
| Mark as Completed | `POST /bookings/{id}/complete` |
| (اختياري) بدء الخدمة | `POST /bookings/{id}/start` والحالة `InProgress` |

ملحوظة: في شاشة المزود اعرض الحالة `Confirmed` على إنها «Accepted».

**الملف الشخصي والخدمات:**

- `GET /providers/me` و`PUT /providers/me` بـ `{'headline': ..., 'bio': ..., 'experienceYears': 5}`.
- الخدمات: `GET /providers/me/services` و`POST` بـ `{'categoryId': 1, 'title': ..., 'description': ..., 'prices': [{'bookingType': 'Hourly', 'price': 165}]}`. والتعديل `PUT /providers/me/services/{id}`، والأسعار `PUT /providers/me/services/{id}/prices`، والحذف `DELETE` وده بيعطّل الخدمة بس.
- المواعيد: `GET` و`PUT /providers/me/availability` بـ `{'slots': [{'dayOfWeek': 0, 'startTime': '08:00', 'endTime': '20:00'}]}`.

## 11. شاشات الأدمن

- **Admin Control Panel:** `GET /admin/stats` يرجّع `services` و`providers` و`totalBookings` و`platformVolume` (للمربعات الأربعة)، وكمان `approvedProviders` و`pendingProviders` و`customers` و`completedVolume`.
- **Identity Verification Queue:** `GET /admin/providers?status=Pending`. كل عنصر: `userId` و`fullName` و`email` و`address` و`verificationStatus` و`documentsComplete` وغيرهم (Pending بتيجي أول).
- **Inspect Details & Docs:** `GET /admin/providers/{id}` يرجّع الاسم والإيميل والتليفون وتاريخ الميلاد والعنوان و`nationalIdUploaded` و`criminalRecordUploaded`.
- **عرض الصورة:** `GET /admin/users/{id}/documents/NationalId` (أو `CriminalRecord`)، ولازم يتبعت التوكن، فاستخدم bytes:

```dart
final r = await dio.get('/admin/users/$id/documents/NationalId',
    options: Options(responseType: ResponseType.bytes));
Image.memory(Uint8List.fromList(r.data));
```

- **القبول والرفض:** `POST /admin/providers/{id}/approve` (بيرجع 400 لو المزود ما رفعش الصورتين)، و`POST /admin/providers/{id}/reject` بـ `{'reason': '...'}`.
- المستخدمين: `GET /admin/users?role=` و`PATCH /admin/users/{id}/status` بـ `{'isActive': false}`.
- التصنيفات: `GET /categories/all` و`POST /categories` و`PUT /categories/{id}` بـ `{'name': ..., 'description': ..., 'isActive': true}`.

## 12. حالات الحجز

| الحالة | المعنى |
| --- | --- |
| `Pending` | العميل أنشأ الحجز وبينتظر المزود |
| `Confirmed` | المزود قبل الحجز (والوقت اتحجز) |
| `InProgress` | الخدمة بدأت (اختياري) |
| `Completed` | الخدمة خلصت |
| `Cancelled` | اتلغى أو اترفض، والسبب في `cancellationReason` |

الحالتان `Accepted` و`Disputed` محجوزتين للاستخدام لاحقًا.

## 13. اللي لسه مش موجود

- نسيت كلمة السر، وتسجيل الدخول بجوجل.
- البحث الموحد في الرئيسية، والخدمات الشائعة، ومساعد الذكاء الاصطناعي.
- الدفع، وإرسال التقييمات، والشكاوى.
- إشعارات Push، ورسائل الأخطاء بالعربي (اترجم رسائل `message` في التطبيق).

## 14. ملخص الـ endpoints

| Method | المسار | مين |
| --- | --- | --- |
| POST | `/auth/register` و`/auth/login` | عام |
| GET / PUT | `/auth/me` | أي حساب |
| PUT | `/auth/me/settings` | أي حساب |
| GET | `/users/me/documents` | عميل أو مزود |
| POST | `/users/me/documents/{NationalId or CriminalRecord}` | عميل أو مزود |
| GET | `/categories` | عام |
| GET | `/providers` و`/providers/{id}` | عام |
| GET | `/bookings/quote` | عام |
| POST | `/bookings` | عميل |
| GET | `/bookings` و`/bookings/{id}` | عميل أو مزود أو أدمن |
| POST | `/bookings/{id}/cancel` | عميل أو مزود |
| POST | `/bookings/{id}/accept` و`/reject` و`/start` و`/complete` | مزود |
| GET | `/favorites` | عميل |
| POST / DELETE | `/favorites/{providerId}` | عميل |
| GET / POST | `/notifications` و`/{id}/read` و`/read-all` | أي حساب |
| GET / PUT | `/providers/me` و`/providers/me/dashboard` و`/providers/me/status` | مزود |
| GET / POST / PUT / DELETE | `/providers/me/services` وفروعها | مزود |
| GET / PUT | `/providers/me/availability` | مزود |
| GET | `/admin/stats` و`/admin/providers` و`/admin/providers/{id}` و`/admin/users` | أدمن |
| GET | `/admin/users/{id}/documents/{type}` | أدمن |
| POST | `/admin/providers/{id}/approve` و`/reject` | أدمن |
| PATCH | `/admin/users/{id}/status` | أدمن |
| GET / POST / PUT | `/categories/all` و`/categories` و`/categories/{id}` | أدمن |
