# Платформын хөгжүүлэлтийн төлөвлөгөө

Огноо: 2026-12-12
Төлөв: **төлөвлөгөө, код бичээгүй.** §0-ийн шийдвэрүүдийг баталсны дараа P0-оос эхэлнэ.
Холбоотой: [community-platform-research.md](community-platform-research.md), [livekit-cloud-vs-selfhost.md](livekit-cloud-vs-selfhost.md), [mongolia-hosting-comparison.md](mongolia-hosting-comparison.md), [architecture.md](architecture.md), [journal-module.md](journal-module.md), [news-module.md](news-module.md)

Зорилго: одоогийн MacroScore-ыг **хаалттай гишүүнчлэлтэй санхүү, арилжааны платформ** болгох. MacroScore (heatmap, COT, trend, seasonality, calendar, sessions, simulator) нь платформын **нэг модуль** болно. Шинээр Live, Хичээл, Community модулиуд нэмэгдэнэ.

Хэрэглээ: < 500 гишүүн, ~200 идэвхтэй. 7 хоногт 5 live (Asia, New York session), 1–2 цаг, ~100 үзэгч, 1 host. Үзэгч чатлана, хүсвэл тайзан дээр гарч ярина.

Дараалал: **төлбөр (QPay/Bonum) ба production deploy хамгийн сүүлд.** Mogul-ийн VM нь demo/туршилтын орчин.

---

## 0. Код бичихээс өмнө батлах шийдвэрүүд

| # | Асуулт | Санал | Шалтгаан |
|---|---|---|---|
| D1 | Платформын нэр | Шинэ нэр (эзэмшигч шийднэ). «MacroScore» нь **Macro модулийн** нэр болж үлдэнэ. | Sidebar-ын лого, `brand.name`, имэйл, домэйнд хэрэгтэй. Эцсийн нэр шийдэгдтэл код дотор түр нэр ашиглаж болно. |
| D2 | Macro модуль нээлттэй юу, зөвхөн гишүүдэд үү? | **Одоогийн нээлттэй хуудсуудыг нээлттэй хэвээр үлдээх.** Гишүүнчлэлийн хязгаарлалтыг route бүрт тохиргоогоор (`RequiredTier`) нэмэх боломжтой болгох. | Нээлттэй heatmap нь шинэ гишүүн татах сурталчилгаа болно. Дараа нь нэг тохиргоогоор хаах боломжтой. |
| D3 | Гишүүнчлэлийн түвшин | Эхлэлд **нэг төлбөртэй түвшин** («Гишүүн») + роль: Owner, Admin, Moderator, Host. Туршилтын эрхийг урилгын код + `ValidUntil`-ээр. | Төлбөр сүүлд хийгдэх тул admin гараар идэвхжүүлнэ. Олон түвшин эрт хэрэггүй. |
| D4 | Модулийн дараалал | **Суурь → Live → Хичээл → Community** | Бизнесийн цөм нь 7 хоногт 5 удаа хийдэг live. Live-ийн бичлэг нь хичээлийн сан руу ордог тул Хичээл дараа нь. |
| D5 | Live бичлэг | LiveKit egress → R2 (автомат), нөөц нь host-ын OBS бичлэгийг upload хийх | Replay автоматаар үүснэ. Self-host руу шилжихэд egress-ийн CPU зардлыг дахин үнэлнэ. |
| D6 | Репозитор | **Энэ монорепо, нэг API project.** Модулиудыг folder ба Postgres schema-аар салгана. Solution/project-ийн нэрийг өөрчлөх нь гоо сайхны асуудал, дараа хийнэ. | Нэг auth, нэг deployment. Одоо байгаа хүснэгтүүдийг зөөхгүй (migration-ий эрсдэл). |
| D7 | Mobile | Энэ төлөвлөгөөнд **PWA** л. Native апп дараа. | |
| D8 | Journal backend (P1), News модуль | Энэ төлөвлөгөөний MVP-ийн дараа. Тэдний баримт бичиг хэвээр хүчинтэй. | Live, хичээл илүү чухал. |

---

## 1. Одоогийн байдал (2026-12-12)

| Хэсэг | Байдал |
|---|---|
| Backend | `backend/src/Scorecard.Api` (.NET 9, EF Core 9, Npgsql, snake_case). Vertical slice: `Features/{Assets, Backtest, Calendar, Catalogue, Dashboard, Heatmap, Identity, Ingestion, Positioning, Scores, TopSetups}`. `SyncWorker` (BackgroundService), гадаад provider-ууд (FRED, CFTC, ECB…). |
| Auth | ASP.NET Identity (Guid key), `/api/v1/auth`. Bearer token-ыг Next.js httpOnly cookie болгож хадгалдаг. Middleware session сунгадаг. Admin policy `/api/v1/admin` дээр route convention-оор. `IUserOwned` tenancy guard + model test. Роль: зөвхөн `admin`. |
| Frontend | Next.js 15 App Router, `app/[locale]/…` (mn/en, next-intl), sidebar: heatmap, analysis (cot/trend/seasonality), journal, calendar, sessions, simulator, indicators. Нээлттэй/хувийн fetch-ийн салгалт (`apiGetPrivate`, no-store). |
| Journal | P0 (auth) бэлэн. P1 UI нь fixture дээр (`JOURNAL_USES_API = false`), backend байхгүй. |
| News | Зөвхөн төлөвлөгөө. |
| Docker | `postgres:17-alpine` + API. |

## 2. Зорилтот бүтэц

### 2.1 Модулиуд

| Модуль | Агуулга | Postgres schema |
|---|---|---|
| **Platform** (суурь) | Гишүүнчлэл, роль, урилга, эрх шалгах (entitlement), мэдэгдэл, файл (R2), realtime (SignalR), audit log | `platform` |
| **Live** | Хуваарь (давтагддаг session), өрөө, тайзан дээр гаргах, чат, бичлэг, ирц | `live` |
| **Learning** (Хичээл) | Курс → модуль → хичээл, видео/PDF/текст, явц, live replay | `learning` |
| **Community** | Space, пост, сэтгэгдэл, reaction, mention, гишүүдийн жагсаалт, moderation | `community` |
| **Macro** (одоогийнх) | Heatmap, COT, trend, seasonality, calendar, sessions, simulator, backtest | `public` (одоогийнхоороо, зөөхгүй) |
| **Journal** (одоогийнх) | Арилжааны тэмдэглэл | Дараа |
| **Billing** | QPay/Bonum, нэхэмжлэх, сунгалт, e-barimt | `billing`, хамгийн сүүлд |

### 2.2 Backend бүтэц: Controller → Service → (Repository)

**Шийдвэр (2026-12-12, «дунд хувилбар»):** minimal API + handler-ийн оронд танай бусад төслүүдтэй ижил давхаргатай загвар руу шилжинэ:

| Давхарга | Үүрэг | Дүрэм |
|---|---|---|
| **Controller** | HTTP: route, binding, status code, `[Authorize]`, `ProducesResponseType` | Бизнесийн логикгүй. Service-ийг л дуудна. |
| **Service** | Бизнесийн логик, эрх шалгах, DTO-д хөрвүүлэх | Одоогийн `*Handler` → `*Service`. |
| **Repository** | Зөвхөн **бичих талын aggregate** (Membership, LiveSession, Course, Post): ачаалах, хадгалах, invariant | **Generic `IRepository<T>` байхгүй.** Тухайн aggregate-д тусгайлсан method-ууд. |
| **Унших query** | Хуудсанд зориулсан projection (heatmap, feed, хуваарь) | Service дотор `AppDbContext`-ээр шууд, `AsNoTracking`. Repository-д оруулахгүй. |

[architecture.md](architecture.md)-ын «No repository pattern» болон «Endpoints auto-register» шийдвэрүүдийг энэ шийдвэр орлоно.

```
backend/src/Scorecard.Api/
  Controllers/
    Macro/      HeatmapController, AssetsController, PositioningController, CalendarController, ...
    Admin/      IngestionController, MembersController, ...       ← [Authorize(Policy = Admin)] суурь class-аас
    Platform/   MeController, InvitesController, NotificationsController, FilesController
    Live/       LiveEventsController, LiveSessionsController, LiveWebhookController
    Learning/   CoursesController, LessonsController, ProgressController
    Community/  SpacesController, PostsController, CommentsController, ModerationController
  Services/     (модуль бүрээр, controller-тэй ижил бүлэглэл)
  Repositories/ MembershipRepository, LiveSessionRepository, CourseRepository, PostRepository
  Contracts/    Request/response DTO-ууд (одоогийн record-ууд энд шилжинэ)
  Hubs/         LiveHub, CommunityHub, NotificationHub
  Infrastructure/
    LiveKit/    LiveKitTokenFactory.cs, RoomServiceClient.cs (Twirp HTTP), WebhookVerifier.cs
    Storage/    R2Storage.cs (AWSSDK.S3, presigned GET/PUT, multipart)
    (одоогийн Database, Providers, Scheduling, Identity, Localization хэвээр)
  Scoring/, Domain/  хэвээр
```

- Entity configuration бүр `ToTable(name, schema)`-ээр өөрийн schema-д. Нэг `AppDbContext` (Identity-тэй нэг transaction).
- `MapIdentityApi` (`/api/v1/auth`) нь minimal API хэвээр үлдэнэ. Controller-тай зэрэгцэн ажиллана.
- LiveKit-д албан ёсны .NET SDK байхгүй. Token = HS256 JWT (`System.IdentityModel.Tokens.Jwt`, video grant claim). Server API = Twirp (`POST /twirp/livekit.RoomService/...`, JSON). Webhook = `Authorization` header дахь JWT + body-ийн sha256-аар баталгаажуулна.
- Шинэ background ажлууд нь одоогийн `SyncWorker`-ийн загвараар (BackgroundService). Hangfire шаардлагагүй.
- SignalR нэг node дээр in-memory. Олон node болоход Valkey backplane нэмнэ.

### 2.3 Frontend бүтэц

```
app/[locale]/
  (macro)/      heatmap, cot, trend, seasonality, calendar, sessions, simulator, indicators, assets   ← одоогийн route-ууд, URL өөрчлөгдөхгүй
  (community)/  feed (нүүр), live, live/[id], classroom, classroom/[course]/[lesson], members, members/[id]
  journal/ …
  admin/        members, invites, live, courses, moderation
```

- Route group (`(macro)`) нь URL-д нөлөөлөхгүй. Зөвхөн layout болон эрхийн хяналтыг бүлэглэнэ.
- **Нэрийн зөрчил:** `/calendar` нь эдийн засгийн календарь. Live-ийн хуваарийг `/live` хуудасны «Хуваарь» таб болгоно.
- Sidebar-ын хэсгүүд: **Community** (Feed, Live, Хичээл, Гишүүд) · **Зах зээл** (Heatmap, Шинжилгээ, Календарь, Арилжааны цаг) · **Хэрэгсэл** (Journal, Simulator, Үзүүлэлтүүд) · **Admin**.
- Нэвтэрсэн гишүүний нүүр хуудас = Feed (дээр нь дараагийн live-ийн баннер). Нэвтрээгүй хүний нүүр = платформын танилцуулга + нээлттэй Macro.
- **SignalR auth:** token нь httpOnly cookie-д байгаа тул browser шууд уншиж чадахгүй. Next route handler `/api/realtime-token` сервер талд cookie уншаад богино хугацаатай access token буцаана. Hub-ууд `access_token` query-ээр баталгаажуулна.

### 2.4 Хөндлөн дүрмүүд (бүх модульд)

| # | Дүрэм | Шалгах арга |
|---|---|---|
| R1 | Хувийн бүх endpoint, LiveKit token, signed URL, hub-д нэгдэх үйлдэл `IEntitlementService`-ээр дамжина | Integration test: «гишүүн бус хэрэглэгч token / URL / пост авч чадахгүй» |
| R2 | Гишүүнчлэлийн өөрчлөлт, оноо **append-only** (`MembershipEvent`, `PointLedger`). Одоогийн төлөв нь тэдгээрээс тооцогдоно. | `architecture.md`-ын R2-той нийцнэ |
| R3 | Хувийн уншилт `apiGetPrivate` (no-store) | Хуваалцсан fetch cache нь хэрэглэгч хооронд өгөгдөл алдагдуулна |
| R4 | API-д нэмсэн шинэ талбарт frontend-ийн хил дээр default утга өгнө | 60 секундын fetch cache хуучин body буцааж болно |
| R5 | Бүх текст mn/en хоёр хэлээр (`messages/*.json`) | Түлхүүр дутуу бол build/typecheck унана |
| R6 | Цаг UTC-ээр хадгалагдана. Давтагддаг хуваарь **эх цагийн бүсээрээ** (NY session = `America/New_York`). | US-ийн зуны цагийн шилжилтээр NY session Улаанбаатарын цагаар 1 цаг хөдөлдөг |
| R7 | Seed хийсэн лавлах өгөгдлийг (space, ангилал) өөрчлөхдөө reconcile замаар | Seed нь өгөгдөлтэй DB-г алгасдаг |
| R8 | Нууц түлхүүрүүд (LiveKit, R2) user-secrets-д. Лог руу хэзээ ч хэвлэхгүй. | FRED key-тэй ижил дүрэм |

---

## 3. Үе шатууд

Хугацааг 1 хөгжүүлэгчээр бүдүүн тооцсон.

### R0. Backend-ийн бүтцийн шилжилт (≈ 3–4 өдөр, P0-ийн өмнө)

Шинэ модуль нэмэхээс өмнө хийнэ. Дараа нь хөрвүүлэх код 2–3 дахин ихэснэ.

1. **Тест бэлдэх:** 27 endpoint бүрийн одоогийн хариуг (status + JSON) snapshot болгож хадгалах integration test. Шилжилтийн дараа ижил байх ёстой.
2. `AddControllers().AddJsonOptions(...)`-д **camelCase enum converter**-ийг бүртгэх. `ConfigureHttpJsonOptions` нь controller-т үйлчилдэггүй тул үүнгүйгээр enum тоо болж frontend эвдэрнэ. Query-ийн enum-ийг case-insensitive уншдаг `QueryEnum`-ийн зан төлөвийг model binder эсвэл service-ийн шалгалтаар хадгална.
3. 27 endpoint → ~11 controller. Route, `WithName` → `[HttpGet(Name = ...)]`, tag, `Produces` → `ProducesResponseType`.
4. Admin: `AdminControllerBase` (`[Authorize(Policy = AuthPolicies.Admin)]`, `[Route("api/v1/admin/...")]`). **Тест:** одоогийн `AdminAuthorizationTests`-ийг controller-т тохируулж, `/api/v1/admin/*` бүх action admin policy-тэй эсэхийг reflection-оор шалгах.
5. `*Handler` → `*Service`, DI бүртгэлийг assembly scan эсвэл модуль бүрийн `AddXxxModule()` extension болгох.
6. Macro-ийн унших query-нүүд service дотор хэвээр (repository-гүй). `IEndpoint` болон `Endpoints.cs`-ийг устгах.
7. Тестүүдийн handler-ийн нэрийг засах, бүх тест ногоон, frontend-ийг API горимоор (`API_BASE_URL`) бүх хуудсаар шалгах.
8. [architecture.md](architecture.md)-ын «Structural decisions»-д орлуулсан тэмдэглэл нэмэх.

**Дуусах шалгуур:** snapshot тестүүд өөрчлөгдөөгүй, admin тест ногоон, frontend-ийн бүх Macro хуудас өмнөхтэйгөө ижил харагдана.

### P0. Платформын суурь (≈ 1.5 долоо хоног)

**Backend**
- Роль нэмэх: `owner`, `moderator`, `host` (одоогийн `admin`-ийн хажууд).
- `platform.memberships` (UserId, Tier, Status, ValidUntil) + `platform.membership_events` (append-only). `platform.invites` (код, хэдэн удаа ашиглах, хугацаа, олгох хоног).
- `IEntitlementService.CanAccess(user, resource)` + `RequireMember` policy.
- Admin endpoint: гишүүнчлэл идэвхжүүлэх/сунгах/цуцлах, урилга үүсгэх.
- `R2Storage` (presigned GET/PUT, multipart). Dev bucket-ийн түлхүүрийг user-secrets-д.
- SignalR суурь + `NotificationHub`. `platform.notifications` хүснэгт.
- `platform.audit_log`: admin үйлдэл бүрийг бичнэ.

**Frontend**
- Sidebar-ыг хэсгүүдээр шинэчлэх, route group-ууд, брэнд (D1).
- Бүртгүүлэхдээ урилгын код оруулах. «Гишүүнчлэл идэвхгүй» хуудас.
- Middleware: хувийн route-ууд дээр нэвтрээгүй бол → `/signin`, гишүүн биш бол → «идэвхгүй» хуудас.
- Admin: гишүүд, урилгын жагсаалт.
- `/api/realtime-token` route + SignalR client.

**Dev орчин**
- `docker-compose.yml`-д `livekit/livekit-server --dev` нэмэх (локал, үнэгүй, webhook нь `host.docker.internal` руу).

**Дуусах шалгуур:** урилгын кодоор бүртгүүлсэн хэрэглэгч гишүүн болж, хувийн хуудас руу орно. Гишүүн бус нь орж чадахгүй (integration test). Admin гишүүнчлэлийг сунгана, audit log-д бичигдэнэ.

### P1. Live (≈ 3 долоо хоног)

**Backend**
- `live.events`: гарчиг, тайлбар, host, давтамж (RRULE + IANA timezone, жишээ нь «Даваа–Баасан 09:30 America/New_York»), үргэлжлэх хугацаа. `live.sessions`: тухайн өдрийн бодит дамжуулалт (Scheduled → Live → Ended), LiveKit room name.
- Host «Эхлүүлэх» → room үүсгэх, host token (`canPublish`, screen share). «Дуусгах» → room хаах.
- Үзэгч token: subscribe-only, TTL ≈ 3 цаг, эрх шалгасны дараа.
- Тайзан дээр гаргах: `live.stage_requests` (гар өргөх → зөвшөөрөх/татгалзах) → RoomService `UpdateParticipant(canPublish)`. Буулгах.
- Webhook: `room_started`, `room_finished`, `participant_joined/left` (ирц), `egress_ended` → `live.recordings`.
- Бичлэг: session эхлэхэд RoomComposite egress → R2 (MP4). Нөөц: admin MP4 upload хийх.
- `LiveHub` (SignalR): чат (`live.chat_messages`-д хадгална), гар өргөх, онлайн тоо. Moderation: мессеж устгах, mute, slow mode.
- Live эхлэхэд гишүүдэд мэдэгдэл (in-app). Эхлэхээс 15 минутын өмнө сануулга (background job).

**Frontend**
- `/live`: одоо явж буй live (байвал том карт), хуваарь (Улаанбаатарын цагаар, хэрэглэгчийн `TimeZoneId`-аар), өмнөх бичлэгүүд.
- `/live/[id]` үзэгч: видео (`@livekit/components-react`), чат, «Ярих хүсэлт», онлайн тоо.
- Host удирдлага: камер/микрофон/дэлгэц хуваалцах (график → 1080p, text content hint), ярих хүсэлтүүдийн дараалал, тайзан дээрх хүмүүсийг удирдах, чатын moderation.
- **Macro холбоос:** live хуудасны хажуугийн самбарт өнөөдрийн өндөр нөлөөтэй макро үйл явдлууд (одоогийн Calendar API). Host чатад хөрөнгийн карт (XAUUSD-ийн оноо) хавчуулна.

**Дуусах шалгуур:** локал LiveKit дээр host + 3 үзэгчтэй live, нэг үзэгч тайзан дээр гарч ярина, чат ажиллана, бичлэг R2-д хадгалагдаж session-д холбогдоно. LiveKit Cloud Build төслөөр ижил урсгал ажиллана (зөвхөн URL/key солигдоно). Гишүүн бус хэрэглэгч token авч чадахгүй (test).

### P2. Хичээл (≈ 2.5 долоо хоног)

**Backend**
- `learning.courses`, `learning.modules`, `learning.lessons` (төрөл: video / document / text / embed), `learning.lesson_assets`, `learning.progress` (UserId, LessonId, байрлал секундээр, дууссан эсэх).
- Upload: admin браузераас R2 руу шууд presigned multipart PUT → дуусахад бүртгэнэ.
- Тоглуулах: эрх шалгаад богино хугацаатай presigned GET (MP4, `faststart`).
- **Replay:** `egress_ended` → «Live бичлэгүүд» курсэд хичээл автоматаар үүсгэнэ (огноо, host, session-ий төрөл).
- Курсын төлөв: Draft / Published, дараалал.

**Frontend**
- `/classroom`: курсын картууд + явцын хувь.
- Хичээлийн хуудас: видео тоглуулагч (үргэлжлүүлж үзэх, хурд), PDF татах, текст, «Дууссан» тэмдэглэгээ, дараагийн хичээл.
- Тоглуулагч дээр гишүүний имэйлээр watermark.
- Admin: курс/модуль/хичээл үүсгэх, чирж дараалуулах, upload-ийн явц.

**Дуусах шалгуур:** admin курс үүсгээд видео + PDF оруулна, гишүүн үзэж явц хадгалагдана. Live бичлэг replay болж автоматаар гарч ирнэ. Signed URL хугацаа дууссаны дараа ажиллахгүй.

### P3. Community (≈ 3 долоо хоног)

**Backend**
- `community.spaces` (Зарлал = зөвхөн admin бичнэ, Ерөнхий, Арилжааны санаа, Асуулт…), `posts` (Tiptap JSON, сервер дээр sanitize), `comments` (1 түвшний thread), `reactions`, `mentions`, `attachments` (R2 зураг), pin, poll (сонголттой).
- `CommunityHub`: шинэ пост/сэтгэгдэл realtime. Mention, хариулт → мэдэгдэл.
- Хайлт: `pg_trgm` + `simple` FTS.
- Moderation: report, устгах, mute/ban, keyword filter. Бүгд audit log-д.
- Embed: `asset:XAUUSD` → Macro-ийн оноотой карт. (Journal backend бэлэн болсны дараа `trade:{id}`.)

**Frontend**
- Feed (нүүр): space-ээр шүүх, пост бичих (зураг, хөрөнгийн карт), сэтгэгдэл, reaction, pin.
- Гишүүдийн жагсаалт, профайл (bio, сүүлийн постууд).
- Мэдэгдлийн хонх (topbar).
- Admin moderation дараалал.

**Дуусах шалгуур:** гишүүд пост бичиж, сэтгэгдэл realtime-аар харагдана. Mention мэдэгдэл ирнэ. Report → moderator устгана → audit log. Гишүүн бус хүн feed-ийг харж чадахгүй (test).

### M1. Demo (Mogul VM) (≈ 3–4 өдөр)

- Docker image-ийг локалд/CI-д build хийгээд VM руу татна (1 vCPU дээр build хийхгүй).
- Swap 2–4 GB, Postgres-ийн бага санах ойн тохиргоо, одоогийн вэбсайттай nginx-ийг хуваалцана (тусдаа домэйн).
- Video: LiveKit Cloud Build төсөл. Файл: R2 dev bucket.
- 10–20 хүнтэй туршилт: 1 бодит live, хичээл, feed.

### P4. Gamification ба мэдэгдэл (≈ 1.5 долоо хоног)

- `platform.point_ledger` (append-only): reaction авсан, хичээл дуусгасан, live-д оролцсон. Түвшин 1–9, leaderboard (7 хоног / сар / бүх цаг).
- Түвшингээр курс нээх (сонголттой).
- Имэйл provider (SES / Postmark / Resend): нууц үг сэргээх, live-ийн сануулга. `LoggingEmailSender`-ийг солино. `RequireConfirmedAccount`-ийг асаах.
- Web Push (VAPID) + PWA manifest.

### P5. Macro модулийн нэгтгэл (≈ 1 долоо хоног)

- Route бүрт `RequiredTier` тохиргоо (D2-ийн дагуу аль хуудсыг хаахыг шийдэх).
- Live хуудас ↔ календарь: өндөр нөлөөтэй үйл явдал (NFP, CPI) дээр «watch party» live товлох.
- Heatmap-аас «энэ хөрөнгийн талаар ярилцах» → community пост.

### P6. Төлбөр (≈ 1.5 долоо хоног)

- `IPaymentProvider` (QPay, Bonum). Нэхэмжлэх → callback → **payment check-ээр баталгаажуулах** → `membership_events`-д сунгалт.
- Idempotency (`sender_invoice_no` unique), callback ирээгүй үед worker шалгана.
- Урьдчилсан төлбөртэй хугацаа (1/3/6/12 сар), дуусахаас 7/3/1 хоногийн өмнө сануулга, 3 хоногийн grace period.
- E-barimt (нягтлан бодогчтой тохирох).

### P7. Production deploy (≈ 1 долоо хоног)

- Сервер: [mongolia-hosting-comparison.md](mongolia-hosting-comparison.md)-ийн дагуу (app+DB нэг VM, 4 vCPU/8 GB). LiveKit: Cloud Ship эсвэл self-host ([livekit-cloud-vs-selfhost.md](livekit-cloud-vs-selfhost.md) §7).
- Backup: WAL-G → R2, сэргээх тест.
- Мониторинг: OpenTelemetry/Sentry, uptime шалгалт, live-ийн өмнөх checklist.
- Self-host LiveKit бол Cloud руу шилжих нөөц тохиргоо.

### Хураангуй

| Үе | Агуулга | Хугацаа | Хуримтлагдсан |
|---|---|---|---|
| R0 | Backend: controller / service / repository | 0.7 д.х | 0.7 |
| P0 | Суурь: гишүүнчлэл, эрх, R2, SignalR | 1.5 д.х | 2.2 |
| P1 | Live | 3 д.х | 5.2 |
| P2 | Хичээл | 2.5 д.х | 7.7 |
| P3 | Community | 3 д.х | 10.7 |
| M1 | Demo (Mogul VM) | 0.5 д.х | 11.2 |
| P4 | Gamification, имэйл, push | 1.5 д.х | 12.7 |
| P5 | Macro нэгтгэл | 1 д.х | 13.7 |
| P6 | Төлбөр | 1.5 д.х | 15.2 |
| P7 | Production | 1 д.х | **≈ 16 д.х (≈ 4 сар)** |

Frontend-ийн дэлгэрэнгүй: [platform-frontend-plan.md](platform-frontend-plan.md).

**MVP (R0–P3 + M1) ≈ 2.7 сар.** Энэ үед live, хичээл, хэлэлцүүлэг ажиллаж, гишүүдийг admin гараар идэвхжүүлнэ.

---

## 4. Эрсдэл

| Эрсдэл | Арга хэмжээ |
|---|---|
| LiveKit-ийн .NET SDK байхгүй | Token/Twirp/webhook-ийг хэдэн файлд өөрсдөө бичнэ, unit test-ээр claim-уудыг шалгана |
| Live-ийн үеэр сервер унах (7 хоногт 5 удаа) | P7-д нөөц тохиргоо, live-ийн өмнөх checklist |
| NY session-ий цаг зуны цагаар хөдлөх | R6: хуваарь `America/New_York`-оор |
| Нэг хөгжүүлэгч дээр 4 сар | Үе бүр бие даан ашиглагдахуйц байдлаар дуусна. Live нь хамгийн түрүүнд. |
| Санхүүгийн зөвлөгөөний зохицуулалт | Хуульчийн дүгнэлт P6-аас өмнө. UI-д «санхүүгийн зөвлөгөө биш» гэсэн анхааруулга P1-ээс. |
