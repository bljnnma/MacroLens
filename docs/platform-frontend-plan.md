# Платформын frontend төлөвлөгөө

Огноо: 2026-12-12
Төлөв: **төлөвлөгөө, код бичээгүй.**
Холбоотой: [platform-development-plan.md](platform-development-plan.md) (backend ба үе шатууд), [journal-module.md](journal-module.md)

Одоогийн frontend: Next.js 15.5 App Router, React 19, Tailwind 4, Radix UI, next-intl 3 (mn/en, `localePrefix: 'always'`), lucide. Өгөгдлийг Server Component-оос `lib/data` seam-ээр (API ↔ fixture) уншина. Бичих үйлдлийг Server Action-оор хийнэ. Token нь httpOnly cookie-д хадгалагддаг, middleware session-ийг сунгадаг. Frontend-ийн тест: `typecheck`, `lint`, `verify:mock`.

---

## 0. Эхлэхийн өмнө

- **Commit хийгээгүй өөрчлөлтүүдийг дуусгах.** Одоо `markets` хуудас, `top-setups-table`, `release-feed`, `markets-workspace` устгагдсан, sidebar, нүүр хуудас, auth, `messages/*.json` өөрчлөгдсөн байна. Route бүтцийг өөрчлөхөөс өмнө эдгээрийг commit хийх, эсвэл буцаах. Ингэхгүй бол хоёр өөрчлөлт холилдоно.
- Backend R0 (controller руу шилжилт) дууссаны дараа API горимоор бүх Macro хуудсыг шалгана.

## 1. Зарчмууд

Одоогийн зарчмууд хэвээр:

| # | Зарчим |
|---|---|
| F1 | **Server Component-оор унших, Server Action-оор бичих.** Token browser-т хэзээ ч гарахгүй. Next нь action-ий origin-ийг шалгадаг. |
| F2 | Хувийн уншилт `apiGetPrivate` (no-store). Хуваалцсан fetch cache-д хувийн өгөгдөл орохгүй. |
| F3 | API-ийн шинэ талбарт `lib/data` хил дээр default утга. |
| F4 | Бүх текст mn/en. Raw API алдааг харуулахгүй, message key болгоно (`lib/admin/actions.ts`-ийн загвараар). |
| F5 | Fixture руу далдуур шилжихгүй: API унавал илэрхий алдаа харуулна. |

Шинэ зарчмууд:

| # | Зарчим | Шалтгаан |
|---|---|---|
| F6 | Browser шууд холбогдох **гуравхан** газар: SignalR hub (API), LiveKit, R2 (presigned URL). Бусад бүх зүйл Next сервероор дамжина. | Token-ийн аюулгүй байдлыг хадгална |
| F7 | **Client island:** интерактив компонент анхны өгөгдлөө RSC-ээс авна. Дараа нь SignalR event болон Server Action-оор шинэчлэгдэнэ. Пост илгээхэд `useOptimistic`. | Анхны ачаалал хурдан, SEO-гүй ч гэсэн хуудас шууд харагдана |
| F8 | Шинэ модулиуд **API-first**. Fixture adapter нэмэхгүй (Live-ийг fixture-ээр хийх боломжгүй, Community/Classroom-д давхар ажил болно). Локал хөгжүүлэлтэд backend + локал LiveKit ашиглана. | Journal-ийн fixture-first арга нь backend байхгүй үед зөв байсан. Одоо backend нэг үе шатанд хамт хийгдэнэ. |
| F9 | Цагийг хэрэглэгчийн `TimeZoneId`-аар `Intl.DateTimeFormat`-аар харуулна. Давтагддаг хуваарийг backend задалж бодит огноо болгон өгнө. | NY session-ий зуны цагийн шилжилтийг нэг газар (backend) шийднэ |
| F10 | Санхүүгийн контент бүхий хуудсанд (live, пост, хичээл) «санхүүгийн зөвлөгөө биш» анхааруулга | Зохицуулалтын эрсдэл |

## 2. Нэмэх сангууд

| Сан | Хэрэглээ | Үе |
|---|---|---|
| `@microsoft/signalr` | Realtime: чат, feed, мэдэгдэл | F0 |
| `livekit-client`, `@livekit/components-react`, `@livekit/components-styles` | Live видео | F1 |
| `@tiptap/react`, `@tiptap/starter-kit` + link/image/mention/placeholder extension | Пост, хичээлийн текст | F2–F3 |
| `@dnd-kit/core`, `@dnd-kit/sortable` | Курсын модуль, хичээлийг чирж дараалуулах | F2 |
| `zod` | Server Action-ий оролтыг шалгах | F0 |
| `sonner` | Toast мэдэгдэл | F0 |
| `openapi-typescript` (dev) | API-ийн type-уудыг OpenAPI-аас үүсгэх (architecture.md-д аль хэдийн зорьсон). R0-ийн дараа OpenAPI баялаг болно. Шинэ модулиудаас эхэлж, Macro-г аажмаар. | F0 |
| `@playwright/test` (dev) | Гол урсгалуудын e2e тест | F0 |

**Нэмэхгүй:** TanStack Query, Redux/Zustand. RSC + Server Action + SignalR хангалттай. Чатын төлөвийг `useReducer`-ээр. Client-side төлөв ихэсвэл дахин үнэлнэ. Видео тоглуулагчийн сан хэрэггүй: native `<video>` + өөрийн controls.

## 3. Мэдээллийн архитектур

### 3.1 Route-ууд

```
app/[locale]/
  (public)/                       нэвтрээгүй хүн ч үзнэ
    page.tsx                      нүүр: нэвтрээгүй → танилцуулга; гишүүн → /feed руу redirect
    signin, signup                signup?invite=CODE
    (macro)/ heatmap, cot, trend, seasonality, calendar, sessions, simulator, indicators, assets/[symbol]
                                  ← URL өөрчлөгдөхгүй. D2-ийн дагуу дараа нь RequiredTier-ээр хааж болно.
  (member)/                       layout: нэвтэрсэн + идэвхтэй гишүүнчлэл шалгана
    feed/                         community нүүр
    feed/[postId]/
    live/                         одоо явж буй + хуваарь + бичлэгүүд
    live/[sessionId]/             үзэгч / host (рольоос хамаарна)
    classroom/
    classroom/[course]/
    classroom/[course]/[lesson]/
    members/, members/[id]/
    notifications/
    journal/ …                    одоогийнх энд шилжинэ
    settings/
  (admin)/admin/                  layout: admin/owner роль
    page.tsx                      тойм
    members/, invites/
    live/                         event, хуваарь
    courses/, courses/[id]/
    moderation/
    sync/                         одоогийн admin-panel (settings-ээс шилжинэ)
  membership/inactive/            гишүүнчлэл идэвхгүй үед
```

- Route group нь URL-д нөлөөлөхгүй. Эрх шалгалтыг group-ийн `layout.tsx`-д **сервер талд** хийнэ (`getSession()` + `/api/v1/me` → membership, roles). Энэ шалгалт эцсийн үг.
- Middleware нь одоогийн session сунгалтыг хийсээр. Нэмэлтээр зөвхөн cookie байгаа эсэхийг хялбархан шалгаж `/signin` руу явуулна (API дуудахгүй).
- `/calendar` нь эдийн засгийн календарь хэвээр. Live-ийн хуваарь `/live` дотор.

### 3.2 Shell

- **Sidebar хэсгүүд:** Community (Feed, Live 🔴, Хичээл, Гишүүд) · Зах зээл (Heatmap, Шинжилгээ ▸, Календарь, Арилжааны цаг) · Хэрэгсэл (Journal, Simulator, Үзүүлэлтүүд) · Admin (зөвхөн admin-д). Нэвтрээгүй хүнд зөвхөн Зах зээл + «Нэгдэх» товч.
- **Live-ийн индикатор:** live явж байхад sidebar-ын «Live» мөрөнд улаан анивчих цэг + topbar-д баннер. Анхны төлөвийг shell RSC-ээс авна, дараа нь `NotificationHub`-ийн `live.started` / `live.ended` event.
- Engine-ийн шинэлэг байдлын цэг (`AppShell`) нь Зах зээл хэсгийн гарчигт шилжинэ. Энэ нь Macro-д хамаатай, бүх платформд биш.
- **Topbar:** мэдэгдлийн хонх (уншаагүйн тоо), account menu-д профайл/тохиргоо. Command palette (`command-palette.tsx`)-д дараа нь курс, гишүүн хайлт нэмнэ.
- Брэнд: `brand.name` болон `metadata.title`-ыг D1-ийн дагуу. «MacroScore» нь Зах зээл хэсгийн нэр болно.

### 3.3 Хуваалцах суурь модулиуд (`lib/`)

| Модуль | Агуулга |
|---|---|
| `lib/realtime/` | SignalR connection singleton (hub бүрт нэг), `/api/realtime-token`-оос token авах, автоматаар дахин холбогдох, `useHubEvent(hub, event, handler)` hook, холболтын төлөвийн индикатор |
| `app/api/realtime-token/route.ts` | Сервер талд cookie уншаад богино хугацаатай access token буцаана (`Cache-Control: no-store`) |
| `lib/upload/` | Server Action-оос presigned URL авах → browser-ээс R2 руу шууд PUT (явцтай, XHR), том файлд multipart, дахин оролдох |
| `lib/data/{platform,live,learning,community}.ts` | Модуль бүрийн API функцууд (`apiGetPrivate` дээр) |
| `lib/{live,learning,community}/actions.ts` | Server Action-ууд (zod-оор шалгана, алдааг message key болгоно) |
| `components/ui/` | Одоо: button, card, dropdown-menu, sheet, tooltip, misc. **Нэмэх:** dialog, tabs (Radix dependency аль хэдийн бий), input, textarea, select, avatar, skeleton, empty-state, toast (sonner) |

## 4. Модуль бүрийн UI (backend-ийн үе шаттай зэрэгцэнэ)

### F0. Суурь (backend R0 + P0-той хамт, ≈ 1 долоо хоног)

- Route group-ууд, sidebar-ын шинэ бүтэц, брэнд.
- `(member)` болон `(admin)` layout-ийн эрх шалгалт, `membership/inactive` хуудас.
- Signup-д урилгын код (`?invite=` URL-аас автоматаар бөглөнө).
- Admin: гишүүд (хайх, идэвхжүүлэх, сунгах, цуцлах, роль өгөх), урилга (үүсгэх, хуулах, хүчингүй болгох).
- `lib/realtime`, `/api/realtime-token`, мэдэгдлийн хонх.
- `lib/upload`, дутуу UI primitive-ууд.
- Playwright: урилгаар бүртгүүлэх → гишүүн feed руу орно; гишүүн бус хүн `(member)` route руу орж чадахгүй.
- mn/en түлхүүрийн тэнцүү байдлыг шалгах script (`scripts/check-messages.ts`) + `typecheck`-д холбох.

### F1. Live (backend P1-тэй хамт, ≈ 1.5 долоо хоног)

**`/live`**
- «Одоо live» том карт (байвал), дараагийн 7 хоногийн хуваарь өдрөөр (хэрэглэгчийн цагаар; NY session-д «Нью-Йоркийн 09:30» гэсэн эх цагийг мөн харуулна), өмнөх бичлэгүүд (replay руу холбоос).

**`/live/[sessionId]` үзэгч**
- `VideoStage`: LiveKit room, адаптив чанар, тайзан дээрх хүмүүсийн grid, дэлгэц хуваалцлыг томоор.
- `ChatPanel`: мессежийн жагсаалт (автоматаар доош гүйлгэх, гараар дээш гүйлгэсэн бол зогсох + «шинэ мессеж» товч), slow mode-ийн тоолуур, устгагдсан мессеж.
- «Ярих хүсэлт» товч → зөвшөөрөгдвөл микрофон/камерын товч гарч ирнэ, «Тайзнаас буух».
- `MacroSidePanel`: өнөөдрийн өндөр нөлөөтэй үйл явдлууд (одоогийн Calendar өгөгдөл), host-ын хавчуулсан хөрөнгийн карт.
- Онлайн тоо, холболтын төлөв, дахин холбогдох UX, live дуусахад «Бичлэг удахгүй гарна» төлөв.
- **Mobile:** видео дээд талд, чат доод sheet. Ихэнх үзэгч утсаар үзнэ гэж тооцож эхлээд mobile-оор загварчилна.

**Host удирдлага (ижил хуудас, host роль)**
- Төхөөрөмж сонгох (камер, микрофон), урьдчилан харах, «Эхлүүлэх» / «Дуусгах».
- Дэлгэц хуваалцах: 1080p, `contentHint: 'text'` (графикийн текст тод харагдана).
- Ярих хүсэлтийн дараалал (зөвшөөрөх / татгалзах), тайзан дээрх хүмүүс (дуу хаах, буулгах).
- Чатын moderation: мессеж устгах, mute, slow mode асаах. Хөрөнгийн карт хавчуулах.
- Бичлэгийн индикатор.

**Admin `/admin/live`:** event үүсгэх (давтамж: 7 хоногийн өдрүүд + цаг + цагийн бүс), host томилох, session-уудын түүх, ирц.

### F2. Хичээл (backend P2-той хамт, ≈ 1.5 долоо хоног)

- `/classroom`: курсын картууд (зураг, тайлбар, явцын хувь, «Үргэлжлүүлэх»).
- Курсын хуудас: модуль/хичээлийн бүтэц (дууссан тэмдэглэгээтэй), хажуугийн цэс.
- **Хичээлийн тоглуулагч:** native `<video>`, хурд, бүтэн дэлгэц, гишүүний имэйлээр хөдөлгөөнтэй watermark. Явцыг pause, `visibilitychange` болон 15 секунд тутамд Server Action-оор хадгална. Signed URL-ийн хугацаа дуусвал шинийг автоматаар авна.
- Баримт бичиг: «Татах» товч → Server Action presigned URL олгоно.
- «Дууссан» товч, дараагийн хичээл.
- **Admin курс засварлагч:** курс → модуль → хичээлийн мод (`@dnd-kit` чирэх), хичээлийн маягт (төрөл, Tiptap текст, видео/файл upload явцтай), Draft/Published, урьдчилан харах.

### F3. Community (backend P3-тай хамт, ≈ 1.5 долоо хоног)

- **Feed:** space-ийн табууд, pin хийсэн пост дээр, cursor-оор цааш ачаалах (Server Action), realtime-аар шинэ пост ирэхэд «N шинэ пост» товч (feed-ийг үсрүүлэхгүй).
- **Пост бичих:** Tiptap (bold, жагсаалт, холбоос, зураг upload), `@` mention автоматаар гүйцээх, **хөрөнгийн карт оруулах** (`asset:XAUUSD` → одоогийн `score-badge`, `bias-gauge` компонентуудыг ашиглана), poll (сонголттой).
- `PostCard`: reaction, сэтгэгдлийн тоо, засах/устгах (өөрийнх), report.
- Постын хуудас: сэтгэгдэл (1 түвшний thread), realtime-аар нэмэгдэнэ.
- Гишүүдийн жагсаалт, профайл (bio, түвшин, сүүлийн постууд).
- `/notifications`: бүх мэдэгдэл, уншсан болгох.
- **Admin moderation:** report-ийн дараалал, устгах/mute/ban, audit log харах.

### M1. Demo

- Image-ийг локалд build хийнэ (`next build` 1 vCPU дээр боломжгүй). `output: 'standalone'` тохиргоо.
- Mobile + desktop дээр гол урсгалуудыг гараар шалгах checklist.

### F4. Gamification, PWA (≈ 1 долоо хоног)

- Аватар дээр түвшний тэмдэг, leaderboard (7 хоног / сар / бүх цаг), түвшингээр нээгдэх курс дээр цоож.
- PWA manifest, «Нүүр дэлгэцэнд нэмэх».
- Web Push бүртгэл (зөвшөөрөл асуух UX, live эхлэх мэдэгдэл), мэдэгдлийн тохиргоо.
- Нууц үг сэргээх, имэйл баталгаажуулах хуудсууд.

### F5. Macro нэгтгэл (≈ 0.5 долоо хоног)

- Хөрөнгийн хуудсанд «Community-д ярилцах» товч (хөрөнгийн карттай пост бэлдэнэ).
- Календарийн өндөр нөлөөтэй үйл явдал дээр «Watch party live» (admin/host).
- `RequiredTier` тохиргоогоор хаагдсан Macro хуудсанд «Гишүүдэд зориулсан» teaser.

### F6. Төлбөр (≈ 1 долоо хоног)

- Багц сонгох (1/3/6/12 сар), QPay/Bonum QR modal + банкны апп руу deeplink (утсан дээр), төлбөрийн төлөвийг SignalR event-ээр (`payment.confirmed`).
- Гишүүнчлэлийн хуудас: дуусах огноо, төлбөрийн түүх, e-barimt.
- Дуусахаас 7/3/1 хоногийн өмнө баннер, grace period-ийн төлөв.

## 5. Хугацаа

| Үе | Frontend | Backend-ийн үе |
|---|---|---|
| F0 | 1 д.х | R0 + P0 |
| F1 | 1.5 д.х | P1 |
| F2 | 1.5 д.х | P2 |
| F3 | 1.5 д.х | P3 |
| F4 | 1 д.х | P4 |
| F5 | 0.5 д.х | P5 |
| F6 | 1 д.х | P6 |
| **Нийт** | **≈ 8 д.х** | Backend-ийн [төлөвлөгөөний](platform-development-plan.md) 16 д.х-т багтсан |

Нэг хөгжүүлэгч бол үе бүрийн дотор backend-ийг эхэлж, frontend-ийг дараа нь хийнэ. API-ийн гэрээг (OpenAPI → type) эхэнд тогтооно.

## 6. Тест

| Түвшин | Юу |
|---|---|
| `typecheck`, `lint`, mn/en түлхүүрийн шалгалт | Commit бүрт |
| Playwright e2e | Урилгаар бүртгүүлэх, гишүүн бус хүн хаалттай хуудсанд орохгүй, live-д үзэгчээр нэгдэх + чат (локал LiveKit), ярих хүсэлт → зөвшөөрөх, хичээл үзээд явц хадгалагдах, пост + сэтгэгдэл, admin гишүүнчлэл сунгах |
| Гараар | Mobile дээр live (iOS Safari, Android Chrome), удаан сүлжээ, графикийн дэлгэц хуваалцлын текст тод эсэх |
