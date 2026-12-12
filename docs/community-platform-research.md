# Хаалттай гишүүнчлэлтэй community платформ: tech stack, server spec, архитектур

Огноо: 2026-12-11
Хамрах хүрээ: Skool маягийн **хаалттай гишүүнчлэлтэй community**: host livestream, сургалтын материал, нээлттэй хэлэлцүүлэг. Санхүү, хөрөнгө оруулалт, арилжааны цогц системийн (Scorecard, Journal, News модулиуд) эхний давхарга болно.
Төлөв: зөвхөн судалгаа, код бичээгүй. Үнийн дүнг 2026-12 сард нийтлэгдсэн эх сурвалжаас авсан. Гэрээ байгуулахаас өмнө албан ёсны хуудаснаас дахин шалгах.

---

## 1. Дүгнэлт

| Асуулт | Хариу |
|---|---|
| Бэлэн Skool ашиглах уу, өөрсдөө хийх үү? | **Өөрсдөө хийх.** Skool ($9 / $99 сард) хурдан эхлүүлэхэд тохиромжтой. Гэхдээ QPay, e-barimt, монгол UI-гүй, Scorecard/Journal-тай нэгтгэх боломжгүй. Тэгвэл «цогц систем» гэсэн зорилгод хүрэхгүй. |
| Юуг бэлнээр авах вэ? | **Видео ба live дэд бүтцийг.** WebRTC SFU, transcoding, CDN-ийг өөрсдөө ажиллуулах нь хамгийн их зардал, эрсдэлтэй хэсэг. Live: **LiveKit Cloud**. Видео сан: **Cloudflare Stream** (дараа нь R2 + HLS). Файл: **Cloudflare R2**. |
| Tech stack | Одоогийн стекийг үргэлжлүүлнэ: **ASP.NET Core 9 + EF Core + PostgreSQL 17 + ASP.NET Identity** (backend), **Next.js 15 + React 19 + Tailwind 4 + next-intl** (frontend). Нэмэлтээр **SignalR** (realtime), **Valkey/Redis** (cache, backplane), **background worker**. |
| Архитектур | **Modular monolith**. Одоогийн `Scorecard.sln` дотор Community, Learning, Live, Billing модулиудыг тусад нь (Postgres schema-аар) нэмнэ. Microservice хийх шаардлагагүй, бүх видео урсгал гадны үйлчилгээгээр дамжина. |
| Сервер | Эхлэл (≤2,000 гишүүн): **app 4 vCPU/8 GB + DB 4 vCPU/16 GB** хоёр VM, өмнө нь Cloudflare. Видео сервер дээгүүр дамжихгүй тул origin-ий ачаалал бага. |
| Хаана байршуулах? | Монголын DC (S-Systems, Mobicom, Itools, Unitel) эсвэл ойрын бүс (Сөүл/Токио/Сингапур). Hetzner 2026 онд үнээ 2–3 дахин өсгөсөн тул «хамгийн хямд» гэдэг давуу тал алга болсон. Дотоодын DC-ээс үнийн санал авахыг зөвлөнө. |
| Сарын зардал (500 гишүүн) | Видео + live ≈ **$260**, сервер ≈ $40–100 (байршлаас хамаарна). Доорх §7-г үз. |
| Сарын зардал (5,000 гишүүн) | Cloudflare Stream-ээр ≈ **$2,000**. Видео санг R2 + өөрсдийн HLS руу шилжүүлбэл ≈ **$800** (ихэнх нь live). |
| Гол эрсдэл | (1) Хөрөнгө оруулалтын зөвлөгөө өгөх нь тусгай зөвшөөрөл шаардаж магадгүй. СЗХ-ны журмыг хуульчаар шалгуулах. (2) Монголд Stripe ажиллахгүй тул сар бүр автоматаар төлбөр татах боломж хязгаарлагдмал. Урьдчилсан төлбөртэй хугацаа (1/3/6/12 сар) загвар хэрэгтэй. (3) Видео хулгайлалтыг бүрэн зогсоох боломжгүй, зөвхөн саатуулна. |

---

## 2. Skool-ийн бүтэц: юуг хуулбарлах вэ

Skool-д таван үндсэн хэсэг бий. Тэдгээрийг манай системд дараах байдлаар буулгана:

| Skool | Үүрэг | Манай хувилбар |
|---|---|---|
| **Community** (feed) | Пост, сэтгэгдэл, like, ангилал, pin | `community` модуль: Space → Post → Comment, reaction, pin, poll. Нээлттэй хэлэлцүүлэг энд явагдана. |
| **Classroom** | Курс → модуль → хичээл, явцын хувь | `learning` модуль: Course → Module → Lesson (видео, PDF, текст), явц, quiz. |
| **Calendar** | Live үйл явдлын хуваарь | `live` модуль: LiveEvent, сануулга, цагийн бүс (Asia/Ulaanbaatar). |
| **Members / Leaderboard** | Гишүүд, оноо, түвшин | Gamification: оноо (append-only ledger), 1–9 түвшин, түвшингээр курс нээгдэх. |
| **Skool Call / Webinar** | Бүлгийн дуудлага, нэг-олон руу дамжуулалт | LiveKit өрөө: host + «тайзан» дээрх гишүүд, бусад нь үзэгч. Бичлэг автоматаар «Replays» курс руу орно. |

Skool-д **байхгүй**, манайд давуу тал болох зүйлс:
- QPay, e-barimt, монгол хэл (`mn` locale аль хэдийн бий).
- Пост дотор **Scorecard хөрөнгийн карт** (жишээ нь XAUUSD-ийн оноо), **Journal-ын арилжаа** хуваалцах.
- Live үйл явдлыг **макро календартай** холбох (NFP, CPI гарах үеийн «watch party»).
- Нэг бүртгэлээр Scorecard, Journal, Community гурвыг ашиглах. Гишүүнчлэлийн түвшингээр Scorecard-ын premium хэсгийг нээх.

**Хаалттай (private)** гэдгийг хэрэгжүүлэх:
- Урилгын холбоос, эсвэл элсэх асуулга бөглүүлээд admin баталгаажуулна.
- Төлбөр төлсөн гишүүнд л нээгдэнэ. Space, Course бүр `RequiredTier`-тэй.
- Нэвтрээгүй хүнд зөвхөн нүүр хуудас («about») харагдана. SEO индекслэлгүй.

---

## 3. Шийдлийн сонголтууд (build vs buy)

### 3.1 Бүхэлд нь бэлэн платформ

| Сонголт | Давуу | Сул |
|---|---|---|
| **Skool** ($9 Hobby / $99 Pro сард, гүйлгээний шимтгэлтэй) | 1 өдөрт эхэлнэ, live call, classroom, gamification бэлэн | QPay байхгүй, монгол UI байхгүй, өгөгдөл өөрийнх биш, Scorecard-тай нэгдэхгүй |
| **Circle / Mighty Networks / Kajabi** | Илүү уян хатан, зарим нь өөрийн домэйн | Мөн адил төлбөр, нутагшуулалтын асуудал; сарын $100–400+ |
| **Discourse** (open source, Ruby/Ember) | Хэлэлцүүлгийн хамгийн бэлэн шийдэл, self-host | Тусдаа стек, тусдаа auth (SSO хийх хэрэгтэй), live/classroom байхгүй |

**Санал:** Эдгээрийг зөвхөн **зах зээлийн туршилт** (санааг 1–2 сар шалгах) хийхэд ашиглах. Удаан хугацаанд өөрсдийн систем рүү шилжинэ.

### 3.2 Бүрэлдэхүүн хэсгээр (санал болгож буй)

| Хэсэг | Өөрсдөө хийх | Бэлнээр авах | Шалтгаан |
|---|---|---|---|
| Гишүүнчлэл, эрх, төлбөр | ✅ | QPay API | Бизнесийн цөм, нутгийн онцлогтой |
| Хэлэлцүүлэг, feed | ✅ | | CRUD + realtime, төвөгтэй биш |
| Classroom | ✅ | | Энгийн бүтэц, явцын бүртгэл |
| Live видео (WebRTC) | | **LiveKit Cloud** | SFU, TURN, scaling өөрсдөө хийхэд хэцүү |
| Видео сан (VOD) | Дараа нь (R2 + ffmpeg) | **Cloudflare Stream** (эхлэлд) | Transcoding, signed URL, player бэлэн |
| Файл (PDF, зураг) | | **Cloudflare R2** | Egress үнэгүй |
| Хайлт | Postgres FTS (эхлэл) | Meilisearch (self-host) | |
| Имэйл | | Amazon SES / Postmark / Resend | Deliverability |

---

## 4. Tech stack

### 4.1 Одоогийнхыг үргэлжлүүлэх шалтгаан

Одоогийн төсөл: .NET 9 (`net9.0`), EF Core 9 + Npgsql, ASP.NET Identity, FluentValidation, PostgreSQL 17, Next.js 15.5, React 19, Tailwind 4, Radix UI, next-intl (en/mn), Docker Compose. Энэ стек community платформд бүрэн хүрэлцэнэ. Хоёр дахь стек нэмбэл (Node backend, Supabase г.м.) auth болон deployment хоёр дахин нэмэгдэнэ.

### 4.2 Давхарга тус бүрээр

| Давхарга | Технологи | Тайлбар |
|---|---|---|
| Frontend | **Next.js 15 (App Router) + React 19** | `/[locale]/community`, `/classroom`, `/live`, `/calendar`, `/members` route нэмнэ. Server Components-оор feed-ийг SSR хийнэ. |
| UI | Tailwind 4, Radix UI, lucide | Одоогийн. Rich text editor: **Tiptap** (ProseMirror). Markdown биш JSON хадгалж, сервер дээр sanitize хийнэ. |
| Видео player | `@livekit/components-react` (live), Cloudflare Stream player эсвэл **hls.js** (VOD) | |
| API | **ASP.NET Core 9** Minimal API / Controllers | Одоогийн `Scorecard.Api`. |
| Realtime | **ASP.NET Core SignalR** | Live chat, DM, мэдэгдэл, онлайн гишүүд. Олон node болоход **Redis backplane**. |
| ORM / DB | EF Core 9 + **PostgreSQL 17** | Модуль бүрт тусдаа schema: `community`, `learning`, `live`, `billing`. |
| Cache / queue | **Valkey** (Redis-тэй нийцтэй, BSD лиценз) | Session, rate limit, SignalR backplane, feed cache. |
| Background jobs | **Hangfire** (Postgres storage) эсвэл `BackgroundService` + Postgres outbox | Мэдэгдэл, имэйл, видео боловсруулалт, төлбөр шалгах, сунгалтын сануулга. |
| Auth | **ASP.NET Identity** (одоогийн) + cookie (web) / JWT (mobile) | Admin-д 2FA (TOTP) заавал. Нэг хэрэглэгчийн зэрэгцээ session-ийг хязгаарлах (данс хуваалцахаас сэргийлэх). |
| Хайлт | Postgres `pg_trgm` + `simple` FTS → **Meilisearch** | Postgres-д монгол хэлний stemmer байхгүй. `simple` config + trigram эхлэлд хангалттай. |
| Live видео | **LiveKit Cloud** + .NET server SDK (token, webhook) | §5.3 |
| VOD | **Cloudflare Stream** (signed URL) | §5.4 |
| Файл | **Cloudflare R2** (S3 API, presigned URL) | `AWSSDK.S3`-ээр холбогдоно. |
| Төлбөр | **QPay v2** (invoice + callback) | §5.5 |
| Имэйл | SES / Postmark / Resend | Transactional имэйл. |
| Push | Web Push (VAPID) → дараа нь FCM/APNs | PWA-аар эхэлнэ. |
| Mobile | Эхлээд **PWA**, дараа нь **Expo (React Native)** | Live-д LiveKit-ийн React Native SDK бий. |
| Observability | **OpenTelemetry** → Grafana (Prometheus + Loki + Tempo) эсвэл Sentry | |
| CDN / WAF | **Cloudflare** (Улаанбаатарт PoP-той) | DNS, TLS, DDoS, WAF, static cache. |
| CI/CD | Одоогийн git + Docker image → registry → `docker compose` / Kamal | Kubernetes эхлэлд хэрэггүй. |

---

## 5. Архитектур

### 5.1 Ерөнхий зураг

```mermaid
flowchart LR
  subgraph Client
    W[Web: Next.js]
    M[Mobile: PWA → Expo]
    O[Host: browser / OBS]
  end

  CF[Cloudflare<br/>DNS · TLS · WAF · CDN]

  subgraph Origin["Origin (VM-ууд)"]
    FE[Next.js server]
    API[ASP.NET Core API<br/>+ SignalR hub]
    WK[Worker<br/>Hangfire jobs]
    R[(Valkey)]
    DB[(PostgreSQL 17)]
    MS[(Meilisearch)]
  end

  subgraph SaaS["Гадны үйлчилгээ"]
    LK[LiveKit Cloud<br/>WebRTC SFU · Egress]
    CS[Cloudflare Stream<br/>VOD · HLS]
    R2[(Cloudflare R2<br/>файл · бичлэг · backup)]
    QP[QPay v2]
    EM[Email provider]
  end

  W & M --> CF --> FE --> API
  W & M -- websocket --> CF -- SignalR --> API
  API --> DB & R & MS
  WK --> DB & R & EM
  API -- token --> LK
  W & M & O -- WebRTC --> LK
  LK -- egress MP4 --> R2
  LK -- webhook --> API
  WK -- upload --> CS
  W & M -- signed HLS --> CS
  W & M -- presigned --> R2
  API -- invoice --> QP -- callback --> API
```

**Гол зарчим:** видео ба том файлын урсгал **origin-оор огт дамжихгүй**. API зөвхөн эрх шалгаад богино хугацаатай token / signed URL олгоно. Тиймээс origin сервер жижиг байж болно.

### 5.2 Модулиуд (modular monolith)

Одоогийн `docs/architecture.md`-ын зарчмуудтай нийцүүлнэ: оноо, төлбөр, эрхийн өөрчлөлт **append-only**, түүхэн мөрийг засахгүй.

| Модуль | Үндсэн entity | Тэмдэглэл |
|---|---|---|
| **Identity** (одоогийн) | User, Role, Session | Role: Owner, Admin, Moderator, Host/Mentor, Member |
| **Membership** | Community, Tier, Membership, Invite, JoinRequest | `Membership(UserId, Tier, Status, ValidUntil)`. Эрхийг энэ нэг хүснэгтээс шийднэ. |
| **Billing** | Plan, Price, Invoice, Payment, Subscription, EbarimtReceipt | QPay callback → шалгах → Membership сунгах (§5.5) |
| **Community** | Space (ангилал/channel), Post, Comment, Reaction, Poll, Attachment, Mention | Space бүр `RequiredTier`, `IsReadOnly` (зарлал) |
| **Learning** | Course, Module, Lesson, LessonAsset, LessonProgress, Quiz, Certificate | Lesson asset: Stream video id / R2 key / rich text |
| **Live** | LiveEvent, LiveSession, StagePermission, Recording, ChatMessage | Recording → автоматаар Lesson үүсгэнэ |
| **Gamification** | PointLedger (append-only), Level, LevelUnlock | Like авах = +1 оноо. Түвшингээр курс нээгдэнэ. |
| **Notification** | Notification, Preference, PushSubscription, EmailOutbox | In-app + имэйл + push |
| **Moderation** | Report, Mute, Ban, AuditLog, KeywordFilter | Admin үйлдэл бүрийг AuditLog-д бичнэ |
| **Integration** | Scorecard/Journal embed | Пост дотор `asset:XAUUSD`, `trade:{id}` карт |

Эрх шалгах нэг цэг: `IEntitlementService.CanAccess(user, resource)`. Бүх endpoint, signed URL олгох, LiveKit token олгох үйлдэл үүгээр дамжина.

### 5.3 Live дамжуулалт

**Санал: эхлэлд бүх live-ийг LiveKit Cloud-оор.** Үзэгч олон болоход hybrid горим руу шилжинэ.

| Горим | Хэзээ | Саатал | Урсгал |
|---|---|---|---|
| **A. Бүгд WebRTC** (LiveKit) | ≤ ~800 зэрэгцээ үзэгч (Ship план 1,000 холболтын хязгаартай) | < 1 сек | Host ба үзэгчид нэг өрөөнд. Үзэгч гараа өргөөд тайзан дээр гарч асуулт асууж болно. |
| **B. Hybrid** | > ~800 үзэгч | Тайз < 1 сек, үзэгч ~10–20 сек (HLS) | Host + тайзан дээрх хүмүүс LiveKit өрөөнд. LiveKit RTMP egress → Cloudflare Stream live input → үзэгчид HLS-ээр үзнэ. |

Урсгал (горим A):

```mermaid
sequenceDiagram
  participant H as Host
  participant U as Гишүүн
  participant API as API
  participant LK as LiveKit Cloud
  participant R2 as R2
  participant WK as Worker
  H->>API: Event эхлүүлэх
  API->>LK: CreateRoom + room composite egress (MP4 → R2)
  API-->>H: token (canPublish)
  U->>API: /live/{id} нээх
  API->>API: Entitlement шалгах
  API-->>U: token (subscribe only, TTL 2 цаг)
  U->>LK: WebRTC холбогдох
  U->>API: Гар өргөх
  H->>API: Зөвшөөрөх
  API->>LK: UpdateParticipant(canPublish=true)
  H->>API: Дуусгах
  LK-->>API: webhook egress_ended
  API->>WK: Recording боловсруулах job
  WK->>R2: MP4 авах
  WK->>WK: Stream рүү upload, Lesson үүсгэх («Replays»)
```

- **Чат:** LiveKit data channel биш **SignalR**-аар явуулна. Postgres-д хадгалагдаж, moderation (slow mode, mute, keyword filter) хийгдэнэ, hybrid горимын HLS үзэгчдэд ч ажиллана.
- **Host OBS ашиглах бол:** LiveKit Ingress (RTMP/WHIP). Энэ нь transcode минутад тооцогдоно.
- **Self-host LiveKit** (open source, Go) боломжтой. Гэхдээ UDP порт, TURN, bandwidth-ийг өөрсдөө хариуцна. Сард 100+ цаг live хийх болсон үед зардлыг дахин тооцох.

### 5.4 Сургалтын видео (VOD) ба материал

| Үе шат | Шийдэл | Хамгаалалт |
|---|---|---|
| **Эхлэл** | Cloudflare Stream: upload → автомат transcode → HLS/DASH | `requireSignedURLs=true`. API нь 1–2 цагийн хугацаатай signed token олгоно. Домэйн хязгаарлалт. |
| **Өсөлт** (VOD хүргэлт сард $300-аас давах үед) | R2 + өөрсдийн ffmpeg worker (1080p/720p/480p HLS) + hls.js | Cloudflare Worker-ээр signed cookie/token шалгах, R2 egress үнэгүй |
| PDF, слайд, Excel | R2 + presigned GET (5–15 мин) | Хувь хүний watermark (нэр, имэйл) PDF-д серверээс нэмэх |

**Хулгайлалтын эсрэг:** DRM-гүйгээр дэлгэцийн бичлэгийг зогсоох боломжгүй. Бодитоор хийж болох зүйлс:
1. Player дээр гишүүний ID/имэйлийг хөдөлгөөнтэй watermark болгон харуулах (алдагдсан хуулбарын эх сурвалжийг олно).
2. Signed URL-ийн богино TTL.
3. Нэг дансны зэрэгцээ session-ийг 2-оор хязгаарлах.
4. Хэт олон хүсэлтийг rate limit-ээр хаах.

### 5.5 Төлбөр (QPay)

```mermaid
sequenceDiagram
  participant U as Гишүүн
  participant API as API
  participant Q as QPay v2
  U->>API: Plan сонгох (1/3/6/12 сар)
  API->>Q: POST /v2/invoice (sender_invoice_no, amount, callback_url)
  Q-->>API: invoice_id, QR, deeplinks
  API-->>U: QR / банкны апп руу холбоос
  U->>Q: Банкны аппаар төлөх
  Q->>API: callback (зөвхөн мэдэгдэл)
  API->>Q: POST /v2/payment/check (invoice_id)
  Q-->>API: PAID
  API->>API: Payment (append) → Membership.ValidUntil сунгах → e-barimt
  API-->>U: SignalR мэдэгдэл «Идэвхжлээ»
```

- **Callback-д шууд итгэхгүй.** Заавал `payment/check`-ээр баталгаажуулна. Callback ирээгүй тохиолдолд worker 1 минут тутам шалгаж, 15 минутын дараа зогсооно.
- **Idempotency:** `sender_invoice_no` unique. Давхар callback ирвэл давхар сунгахгүй.
- **Давтагдах төлбөр:** QPay-д картаас автоматаар татах стандарт урсгал байхгүй, Stripe Монголын merchant-д ажилладаггүй. Тиймээс **урьдчилсан төлбөртэй хугацаа** + дуусахаас 7, 3, 1 хоногийн өмнө сануулга + 3 хоногийн grace period. Банкны e-commerce gateway-ийн card tokenization-ийг дараагийн шатанд судлах.
- **E-barimt:** борлуулалт бүрт НӨАТ-ын баримт олгох шаардлагатай эсэх, QPay-ийн e-barimt интеграцийг ашиглаж болох эсэхийг нягтлан бодогчтой шалгах.

### 5.6 Realtime ба мэдэгдэл

- SignalR hub-ууд: `CommunityHub` (шинэ пост, сэтгэгдэл, like), `LiveHub` (чат, гар өргөх, онлайн тоо), `NotificationHub`.
- Group: `space:{id}`, `live:{id}`, `user:{id}`. Холбогдох үед entitlement шалгаад group-д нэмнэ.
- 1,500 зэрэгцээ чат хэрэглэгчийг нэг 4 vCPU node даана. Олон node болоход Valkey backplane.
- Live чатын хамгаалалт: slow mode (N секундэд 1 мессеж), мессежийн урт, link хориглох, moderator устгах.

### 5.7 Өгөгдлийн хадгалалт, нууцлал

- **Хүний хувийн мэдээлэл хамгаалах тухай хууль**-ийн дагуу: зөвшөөрөл авах, мэдээллээ татах/устгуулах хүсэлт, өгөгдлийн байршлыг нууцлалын бодлогод тодорхой бичих.
- DB backup: WAL-G → R2 (Infrequent Access), PITR 7–14 хоног, сар бүр сэргээх тест.
- Нууц түлхүүрүүд (QPay, LiveKit, Cloudflare): user-secrets (dev) / орчны хувьсагч эсвэл secret manager (prod). FRED key-тэй адил лог руу хэзээ ч хэвлэхгүй.

---

## 6. Server spec

### 6.1 Ачааллын таамаг

| Үзүүлэлт | Эхлэл | Өсөлт |
|---|---|---|
| Нийт гишүүн | ≤ 2,000 | ≤ 20,000 |
| Зэрэгцээ вэб хэрэглэгч | ≤ 500 | ≤ 3,000 |
| Live зэрэгцээ үзэгч | ≤ 500 (LiveKit) | ≤ 3,000 (hybrid) |
| API RPS (оргил) | ~50 | ~500 |
| DB хэмжээ (жилд) | < 20 GB | < 200 GB |

Видео, файл origin-оор дамжихгүй тул энэ ачаалал жижиг.

### 6.2 Эхлэл (Phase 1)

| Сервер | Spec | Юу ажиллах |
|---|---|---|
| **app-1** | 4 vCPU / 8 GB RAM / 80 GB NVMe | Caddy (reverse proxy), Next.js, ASP.NET Core API + SignalR, Worker, Valkey. Бүгд `docker compose`-оор. |
| **db-1** | 4 vCPU / 16 GB RAM / 200 GB NVMe | PostgreSQL 17 (`shared_buffers` ≈ 4 GB), WAL-G → R2 |
| **staging** | 2 vCPU / 4 GB / 40 GB | Бүгд нэг дор, бага нөөцтэй |

Хамгийн бага төсөвтэй бол app ба db-г нэг **8 vCPU / 16 GB / 200 GB** машинд нэгтгэж болно. Гэхдээ төлбөртэй гишүүдтэй болмогц DB-г салгах.

### 6.3 Өсөлт (Phase 2)

| Сервер | Тоо | Spec | Тэмдэглэл |
|---|---|---|---|
| Load balancer | 1 | Provider LB эсвэл Cloudflare Load Balancing | SignalR-д sticky session эсвэл WebSocket-only |
| app | 2–3 | 4 vCPU / 8 GB | Stateless. SignalR Valkey backplane. |
| worker | 1 | 8 vCPU / 16 GB | ffmpeg transcode (R2 + HLS руу шилжсэн үед CPU их хэрэгтэй) |
| valkey | 1 | 2 vCPU / 4 GB | Persistence (AOF) |
| db primary | 1 | 8 vCPU / 32 GB / 500 GB NVMe | PgBouncer |
| db replica | 1 | 8 vCPU / 32 GB / 500 GB NVMe | Streaming replication: унших ачаалал + failover |
| meilisearch | 1 | 2 vCPU / 4 GB | |
| monitoring | 1 | 2 vCPU / 4 GB | Grafana, Prometheus, Loki |

### 6.4 Байршил

| Сонголт | Давуу | Сул |
|---|---|---|
| **Монголын DC** (S-Systems, Mobicom, Itools, Unitel, Mogul) | Монгол хэрэглэгчдэд хамгийн бага latency, MNT-ээр төлөх, өгөгдөл дотооддоо | Managed DB, LB зэрэг үйлчилгээ хомс. Үнийг санал авч мэдэх. Олон улсын bandwidth-ийн үнэ. |
| **Hetzner** (Сингапур / Герман) | API, Terraform-тэй, найдвартай | 2026-04 ба 2026-06 сард үнэ өссөн (CPX +144–176%, CCX +113–169%). Сингапурын жишээ: CPX22 €26.49, CCX13 €53.99, CCX33 €174.49 сард. Шинэ сервер үүсгэхэд хязгаарлалттай байсан. |
| **AWS / GCP / Azure** (Сөүл, Токио) | Managed Postgres, autoscale, найдвартай | Хамгийн үнэтэй, egress үнэтэй |

**Санал:** Дотоодын 2–3 DC-ээс §6.2-ын spec-ээр үнийн санал авч, Hetzner Сингапуртай харьцуулах. Аль ч тохиолдолд **Cloudflare-ийг өмнө нь тавина** (Улаанбаатарт PoP-той). Видео, файл Cloudflare-ийн сүлжээгээр шууд хүрэх тул origin хаана байх нь зөвхөн API-ийн хурдад нөлөөлнө.

---

## 7. Зардлын тооцоо (сараар, USD)

Таамаглал: сард 4 live × 2 цаг, 720p (~1.5 Mbps ≈ 0.68 GB/цаг/үзэгч), курсын видео сан 50 цаг, гишүүн бүр сард дунджаар 4 цаг VOD үзнэ.

### 7.1 Хувилбар S: 500 гишүүн, live-д 150 зэрэгцээ үзэгч

| Зүйл | Тооцоо | $ |
|---|---|---|
| LiveKit Ship суурь | | 50 |
| LiveKit минут | 150 × 120 × 4 = 72,000 мин (150,000 багтсан) | 0 |
| LiveKit bandwidth | 1,200 үзэгч-цаг × 0.68 ≈ 810 GB; 250 GB багтсан → 560 × $0.12 | ~67 |
| LiveKit бичлэг (transcode) | 480 мин (600 багтсан) | 0 |
| Stream хадгалалт | ~3,500 мин → $5/1,000 | ~20 |
| Stream хүргэлт | 500 × 240 = 120,000 мин → $1/1,000 | 120 |
| R2 (PDF, бичлэгийн MP4, backup ~100 GB) | $0.0185/GB | ~2 |
| Имэйл | | ~5 |
| **Видео + SaaS нийт** | | **≈ $265** |
| Сервер (§6.2) | Байршлаас хамаарна | ~$40–100 |

### 7.2 Хувилбар M: 5,000 гишүүн, live-д 1,500 зэрэгцээ үзэгч

| Зүйл | Зөвхөн LiveKit (Scale) | Hybrid (LiveKit Ship + Stream) |
|---|---|---|
| Суурь | 500 | 50 |
| Минут | 720,000 (1.5M багтсан) → 0 | тайз л → 0 |
| Bandwidth / хүргэлт | 8,100 GB − 3 TB = 5,100 × $0.10 = 510 | Stream 720,000 мин → 720 |
| **Live нийт** | **≈ $1,010** | **≈ $770** |

| VOD | Cloudflare Stream | R2 + өөрсдийн HLS |
|---|---|---|
| Хүргэлт | 5,000 × 240 = 1.2M мин → **$1,200** | Egress үнэгүй. ~12M Class B хүсэлт → ~$1 |
| Хадгалалт | ~$25 | 3 rendition ≈ 3.4 GB/цаг → ~200 GB → ~$4 |
| Нэмэлт | | Worker VM (~$50–150), хөгжүүлэлтийн ажил |
| **Нийт** | **≈ $1,225** | **≈ $60–160** |

**Дүгнэлт:** Эхлэлд Cloudflare Stream хурдан бөгөөд хямд. Гишүүн ~1,500-аас давж VOD хүргэлт сард $300 хүрэх үед R2 + HLS руу шилжүүлэх нь хамгийн том хэмнэлт өгнө. Live нь гишүүн бүрийн хувьд үзсэн хугацаагаар өсөх тул зардлын гол хэсэг хэвээр үлдэнэ.

> Тэмдэглэл: LiveKit, Mux, Cloudflare-ийн тарифын талаар гуравдагч этгээдийн эх сурвалжууд хоорондоо зөрж байсан. Дээрх тоог албан ёсны хуудаснаас (LiveKit `livekit.com/pricing`, R2 `developers.cloudflare.com/r2/pricing`, Stream `developers.cloudflare.com/stream/pricing`) авсан. R2-ийн Standard хадгалалт 2027-01-01-ээс $0.015 → $0.0185/GB болно.

### 7.3 Харьцуулахад

- **Mux:** Live encoding $0.0024–0.0030/мин, хүргэлт ~$0.0008–0.001/мин (эх сурвалж зөрүүтэй). Analytics сайн, үнэ Stream-тэй ойролцоо.
- **Amazon IVS:** Low-latency input $0.20–2.00/цаг, output цаг тутмаар. Real-time stage нь participant-цагаар. AWS-д бүх зүйлээ байршуулбал утга учиртай.
- **Skool Pro:** $99/сар + гүйлгээний шимтгэл. Видео, live үнэгүй мэт боловч нутагшуулалт, нэгтгэл байхгүй.

---

## 8. Хэрэгжүүлэх үе шат

Хугацаа нь 1–2 хөгжүүлэгчид зориулсан бүдүүн тооцоо.

| Үе | Агуулга | Хугацаа |
|---|---|---|
| **P0** Шийдвэр | Хуулийн зөвлөгөө (§9), QPay merchant гэрээ, Cloudflare/LiveKit данс, DC-ийн үнийн санал | 1–2 долоо хоног |
| **P1** Гишүүнчлэл + төлбөр | Membership, Tier, Invite/JoinRequest, QPay invoice/callback/check, сунгалт, сануулга, admin самбар | 2–3 долоо хоног |
| **P2** Community | Space, Post (Tiptap), Comment, Reaction, mention, SignalR realtime, moderation, хайлт (pg_trgm) | 3 долоо хоног |
| **P3** Classroom | Course/Module/Lesson, Stream upload + signed playback, R2 материал, явц, түвшингээр нээх | 3 долоо хоног |
| **P4** Live | Calendar, LiveKit өрөө, тайз/гар өргөх, SignalR чат, бичлэг → Replays | 3 долоо хоног |
| **P5** Gamification + мэдэгдэл | Point ledger, level, leaderboard, имэйл/web push, PWA | 2–3 долоо хоног |
| **P6** Нэгтгэл | Scorecard/Journal embed карт, макро календар → live event, premium tier → Scorecard | 2 долоо хоног |
| **Дараа** | Expo mobile апп, R2 + HLS шилжилт, hybrid live, Meilisearch | Ачааллаас хамаарна |

MVP (P1–P4) ≈ **2.5–3 сар**.

---

## 9. Эрсдэл ба нээлттэй асуултууд

### Эрсдэл
1. **Санхүүгийн зохицуулалт.** Төлбөртэй гишүүдэд арилжааны санаа, сигнал, хөрөнгө оруулалтын зөвлөгөө өгөх нь Үнэт цаасны зах зээлийн тухай хууль болон СЗХ-ны журмаар тусгай зөвшөөрөл (хөрөнгө оруулалтын зөвлөх) шаардаж магадгүй. Энэ судалгаа хуулийн дүгнэлт биш. Эхлэхээс өмнө хуульчаар шалгуулах. Ямар ч тохиолдолд «санхүүгийн зөвлөгөө биш» гэсэн disclaimer, сургалтын (боловсролын) байдлаар байршуулах.
2. **Давтагдах төлбөр** байхгүйгээс гишүүн алдах (churn). Сунгалтын сануулга, урт хугацааны хөнгөлөлт (12 сар = 10 сарын үнэ) хэрэгтэй.
3. **Vendor-ийн үнэ өсөх.** Hetzner 2026 онд хоёр удаа үнэ өсгөсөн. Тиймээс Docker + стандарт протокол (S3, HLS, WebRTC) ашиглаж, нүүх боломжтой байлгах.
4. **Контент хулгайлалт.** §5.4-ийн арга хэмжээгээр саатуулна. Бүрэн зогсоох боломжгүй.
5. **Live-ийн чанар** нь host-ын интернэтээс хамаарна. Host-д 10+ Mbps upload, утастай холболт зөвлөх.

### Шийдвэр гаргах асуултууд
1. Эхний жилд хэдэн гишүүн зорьж байна вэ? Үнэ (₮/сар), tier хэд байх вэ (жишээ нь Free / Member / Pro)?
2. Live хэр давтамжтай, хэдэн host-той вэ? Гишүүд тайзан дээр гарч ярих шаардлагатай юу, эсвэл зөвхөн чатаар асуух уу?
3. Үнэгүй (free) community + төлбөртэй дотоод хэсэг байх уу, эсвэл бүхэлдээ төлбөртэй юу?
4. Mobile аппыг эхний шатанд заавал хийх үү, эсвэл PWA хангалттай юу?
5. Сервер байршил: дотоодын DC уу, гадаад уу? Байгууллагын одоо ашиглаж буй дэд бүтэц байгаа юу?

---

## 10. Эх сурвалж

- LiveKit Cloud үнэ: https://livekit.com/pricing.md
- LiveKit үнийн тооцооны заавар: https://kb.livekit.io/articles/3947254704-understanding-livekit-cloud-pricing
- Cloudflare Stream үнэ: https://developers.cloudflare.com/stream/pricing
- Cloudflare Stream WebRTC (WHIP/WHEP): https://developers.cloudflare.com/stream/webrtc-beta/
- Cloudflare Stream signed URL: https://developers.cloudflare.com/stream/viewing-videos/securing-your-stream
- Cloudflare Stream WebRTC signed URL (2025-04): https://developers.cloudflare.com/changelog/2025-04-14-webrtc-beta-signed-urls
- Cloudflare R2 үнэ: https://developers.cloudflare.com/r2/pricing/
- Cloudflare Улаанбаатар PoP: https://blog.cloudflare.com/mongolia/
- Mux үнэ: https://www.mux.com/docs/pricing/video
- Amazon IVS үнэ: https://aws.amazon.com/ivs/pricing/ , https://docs.aws.amazon.com/ivs/latest/RealTimeUserGuide/rt-costs.html
- Skool үнэ: https://help.skool.com/article/204-skool-pricing , https://www.uscreen.tv/blog/skool-pricing/
- Hetzner үнийн өөрчлөлт: https://docs.hetzner.com/general/infrastructure-and-availability/price-adjustment/ , https://wz-it.com/en/blog/hetzner-price-increase-june-2026-cpx-ccx-alternatives/ , https://northflank.com/blog/hetzner-cloud-server-price-increases , https://www.bitdoze.com/md/de/hetzner-cloud-guenstige-tarife.md
- Монголын DC: https://www.datacentermap.com/mongolia/ulaanbaatar/
- QPay v2 API (гуравдагч этгээдийн баримт бичиг, албан ёсны developer.qpay.mn-ээс шалгах): https://qpay-docs.vercel.app/api-reference/invoices
