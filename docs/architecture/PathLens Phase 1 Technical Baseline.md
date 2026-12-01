# PathLens — Phase 1 Technical Baseline

**Version 1.1 — freeze candidate (final corrections FC-1..FC-6 applied) · Dec 1, 2026 · Status: Official implementation baseline (decided). البنود اللي عليها [Needs verification] لسه محتاجة تأكيد من الفريق.**

**الأدوار:**
- **Senior Software Architect & Technical Project Lead (Claude):** صاحب القرار النهائي في:
  - الـ architecture والـ backend structure
  - الـ database والـ API design
  - الـ integration بين الـ components
  - الـ technical standards
  - ترتيب الـ tasks وأولوياتها والـ dependencies
  - كاتب الـ OpenAPI contract (`claude/PathLens OpenAPI v1.0.yaml`، ومكانه في الـ repo `/contracts/openapi.yaml`)
- **Back-end lead (Omar):** التنفيذ، والـ integration، والتنسيق، وتقارير التقدم. وبيمشّي الـ approval process بتاع Plan §6 وبيسجّله.
- **مراجعة الـ contract والتوافق مع التنفيذ:**
  - Raghad: الـ schema والـ data.
  - Abdaltwab: الـ frontend.
  - أي incompatibility بيرفعوها بترجع للـ Architect ياخد فيها قرار.

> v1.1 بتحل محل v1.0. الـ architecture والاتجاه زي ما هما. التغييرات في القسم 12، والتصحيحات النهائية FC-1..FC-6 في آخره.
> نصوص تعديلات الـ Proposal والـ Plan وMetrics.md حرف بحرف موجودة في `claude/PathLens Doc Sync and Freeze Checklist.md`، واتطبّقت على نسخ الـ Project يوم Dec 1. نقلها للـ team masters والـ repo لسه **Pending**.

---

## 0. إزاي تقرا الملف ده

- الملف ده هو **المرجع التقني لـ Phase 1**. القرارات اللي فيه محسومة ونشتغل عليها.
- كل بند عليه label من تلاتة:
  - **[Confirmed from files]**: مكتوب في ملف من ملفات المشروع، ومعاه اسم الملف والـ section.
  - **[Your decision]**: قرار الـ architect، اتاخد عشان نمشي ومش متساب مفتوح.
  - **[Needs verification]**: القرار نفسه محسوم، بس فيه قيمة لازم تتأكد على الـ lab أو الـ infra. مكتوب مين يتحقق وإزاي. لو النتيجة طلعت مختلفة، بيتغير **config بس، مش code**.
- أي تغيير بعد كده يتسجل في `/docs/decisions.md` في الـ repo: رقم القرار، والتغيير، والسبب، والتاريخ.
- الملف ده **مش بيقول إن أي ملف أو infra اتعدّل**. التعديلات المطلوبة في القسم 10.

اختصارات أسماء الملفات: **Proposal** = `PathLens Proposal.md` (v2) · **Plan** = `PathLens Phase 1 Execution Plan.md` · **Topology** = `Topology.yaml` · **Metrics** = `Metrics.md`

---

## 1. ترتيب مصادر الحقيقة

1. **Topology.yaml: ثابت.** بيعكس الـ lab اللي اتبنى فعلاً. لو أي ملف تاني اتعارض معاه، **الملف التاني هو الغلط**.
   - الـ header بيقول "topology v6".
   - `version: 1` معناه **schema version** للملف، مش topology version.
2. **الـ Baseline ده:** لكل القرارات التقنية.
3. **Proposal وPlan وMetrics:** drafts، وبيتعدّلوا حسب القسم 10.

---

## 2. المشروع في صفحة واحدة (Phase 1 فقط)

### الهدف
- [Confirmed from files] Phase 1 = contracts، وlab، وdemo app واحد، وmetrics وtraces بتوصل للـ backend والـ UI (Plan §1).
- الـ root-cause engine والـ incidents والـ AI كلهم Phase 2 (Proposal §5).

### لحظة الـ demo اللي بنبني ليها [Your decision]
1. `docker compose up`، والـ UI يفتح على الـ topology الحقيقية: 7 nodes و6 links.
2. الـ client بيبعت load. الـ UI يعرض trace records، وكل record فيه:
   - `client_ms`: **measured**، من الـ span.
   - `server_ms`: **measured**، من PostgreSQL.
   - `outside_db_ms`: **derived**. ده الوقت اللي الـ call قضاه برا PostgreSQL.
3. نعمل `tc netem` delay على L3. اللي هيحصل:
   - `outside_db_ms` يزيد، و`server_ms` يفضل ثابت.
   - الـ `latency_ms` بتاع L3 (ICMP probe، **measured**) يزيد في نفس الوقت.
   - الـ link يقلب لونه على الخريطة.

   **الاستنتاج إن المشكلة في الـ network جاي من الدليلين مع بعض**، مش من رقم واحد مسمّي نفسه "network".
4. نعمل iperf3 congestion على L2. الـ utilisation توصل لحوالي 95%+ والـ link يحمر.
5. نفس الأحداث دي تظهر في Grafana للـ network team.

### الـ Architecture

```
LAB NETWORK (data plane, Topology.yaml)          MANAGEMENT NETWORK (control plane)
client ─L7─ R1 ─L2─ R2 ─L5─ checkout ──OTLP──►   OTel Collector ──► Tempo ───────┐
            R1 ─L3─ R3 ─L6─ database (10.0.6.10)                                 │ HTTP on demand
            R1 ─L4─ dns          │ jsonlog (read-only volume, if B passes)        │
                                 └──────────────────────────────────────┐        │
                                                  Prometheus ◄── exporters ──────┤ (1 s / 15 s)
                                                  Grafana               ▼        ▼
                                                  PathLens Back-end (ASP.NET Core)
                                                      │  EF Core + SQL function
                                                      ▼
                                                  Platform PostgreSQL (topology)
                                                      ▲
                                                  React UI ── REST (OpenAPI v1.0)
```

### المبادئ [Your decision]
1. **الـ backend في Phase 1 read-only aggregator.** مش بيكتب أي data غير الـ seed.
2. **Prometheus وTempo هما الـ source of truth.** مفيش copy للـ metrics أو الـ traces في SQL ([Confirmed from files] Plan §3).
3. **الـ topology DB هو القاموس.** أي اسم جاي من برا بيتحول لـ node id عن طريق الـ alias table.
4. **أي حاجة خارجية ورا adapter + config.**
5. **Honest data:** لو مفيش data، القيمة `null` ومعاها السبب. عمرها ما تبقى 0 ولا تخمين. **ومفيش "ok" من غير دليل.**
6. **Measured ≠ derived ≠ estimated.** النوع بيبان في اسم الـ field، وفي `server_ms_source` و`server_ms_status`. وعمر ما قيمة aggregate تتعرض على إنها per-call.
7. **Contract-first:** OpenAPI v1.0 المتجمد هو المرجع.
8. **مفيش speculative abstractions ولا tables لـ Phase 2 في Phase 1.**
9. **مفيش experiment يوقف باقي Phase 1.** أي spike ليه fallback جاهز.

---

## 3. حل التعارضات بين الملفات

| # | التعارض | القرار | الملف اللي يتعدّل |
|---|---|---|---|
| C1 | Proposal §5 و§8.2 والـ Plan بيقولوا topology v6.1، والـ Topology نفسه v6 | **v6 (Topology.yaml)** | Proposal، Plan |
| C2 | Proposal: "pins interface names to v6". Metrics: "not yet confirmed" | أسماء Topology (R1 = eth0..eth3) **حقيقية** | Proposal §8.2، Metrics R1 |
| C3 | Metrics R5/R6: `POST /api/traces`. Proposal §7 وPlan §3: Tempo بس | **Tempo read-only، وR6 اتلغى** | Metrics |
| C4 | Metrics Open item 1: الـ client يتعمله trace؟ | **لأ.** الـ traces بتبدأ من checkout | Metrics |
| C5 | Proposal §8.2: checkout→dns اسمه "traced path" | **"monitored path"** | Proposal |
| C6 | Metrics R5: `dns_ms` و"fresh lookup on every call" | **اتشالوا من Phase 1** | Metrics |
| C7 | Metrics: كله 1 s و7 أيام. Plan: filtered و default | **filtered 1 s / 15 s، وretention 7 أيام explicit** | Plan، Metrics |
| C8 | "host CPU" من node_exporter، مقابل cAdvisor | **cAdvisor** | Proposal §7، Plan |
| C9 | Metrics: cAdvisor `name` = node ID. Topology aliases فيها `r1` و`dnsmasq` | **Topology صح.** المطابقة بالـ aliases | Metrics R2 |
| C10 | Metrics: util من tx على مستوى interface. Plan: util على مستوى link | **per-direction من الـ a-end interface (tx/rx)** | Metrics R2، Plan |
| C11 | Proposal §8.4: link. Metrics: interface IDs | **الاتنين:** interface يتسجل والـ link يتشتق منه | Proposal §8.4 |
| C12 | Proposal §4: "network/host". Metrics: `cpu_saturation` = application | **application** | Proposal §4 |
| C13 | Plan §1 item 5: links + routers. BE-8/BE-A4b: links بس | **links + routers + hops** | Plan |
| C14 | Proposal §7.1 / Plan §3: A الأول، وA ممكن ياخد مكان B | **per-call: B مشروط والـ fallback هو C. A للـ validation بس، ومش per-call أبداً** (DEC-14) | Proposal §7.1، Plan §3 |
| C15 | Metrics R5: `orders-db` | **`database`** | Raghad's sample |
| C16 | Plan BE-A3: "devices" و"topology nodes" | **`node` بس** | Plan |
| C17 | Proposal: fixed-user stub. FE-2: admin/viewer guards | **user واحد، والـ role من env** | Plan (FE-2 note) |
| C18 | Plan §7: fallback "NW-8b node_exporter only" | **يتكتب إنه بيلغي per-container CPU** | Plan §7 |
| C19 | Proposal §4: "separates network delay… using the client span and a database-side time" | الفرق ده **"outside-DB time"، مش "network delay"**. الـ network بيتأكد من الـ probes | Proposal §4، §5 |
| C20 | Plan BE-A3: users وincidents في Phase 1 schema | **يتأجلوا لـ Phase 2** (DEC-07) | Plan |

---

## 4. القرارات

كل قرار فيه: **القرار** · **ليه** · **إيه اللي يتغيّر** · **مين** · **Blocks Phase 1?**

### 4.1 Topology والـ Data model

**DEC-01 · Topology.yaml هو المصدر الوحيد لأسماء الـ entities** [Your decision]
- **القرار:**
  - مفيش أي node أو interface أو link مكتوب hardcoded في الـ backend.
  - كله بيتقري من الـ platform DB، اللي بيتعملها seed من Topology.yaml.
  - مسار checkout→dns (L5, L2, L4) بيتحسب من الـ graph، ومش محتاج `paths:` section.
- **ليه:** الـ lab ثابت. أي تصحيح في الأسماء يبقى re-seed بس.
- **التغيير:**
  - Proposal §5 و§8.2: v6.1 تبقى v6.
  - Plan: §1 item 2، وNW-2 (يبقى "loader only")، وStage 1 gate، وFE-4، وKey hand-offs.
- **مين:** George (loader)، Raghad (seed).
- **Blocks?** لأ.

**DEC-02 · أسماء الـ interfaces** [Confirmed from files] + [Needs verification]
- **القرار:**
  - الأسماء اللي في Topology هي الحقيقية.
  - الـ backend بيتجاهل أي `device` مش موجود في الـ topology، زي `lo` أو interfaces الـ management network.
- **ليه:** node_exporter بيرجّع كل interfaces الـ container، مش اللي في الـ graph بس.
- **Verify:** V1.
- **مين:** George.
- **Blocks?** لأ.

**DEC-03 · الـ Schema** [Your decision]
- **القرار:** الـ tables هي: `node`، `interface`، `link`، `service`، `alias`، `topology_meta`. مفيش `devices`. التفاصيل في القسم 6.
- **ليه:** الـ DB بتطابق الـ yaml بالظبط.
- **التغيير:** Plan BE-A3.
- **مين:** Raghad.
- **Blocks?** T-11.

**DEC-04 · Alias resolution** [Your decision]
- **القرار:**
  - المطابقة exact وcase-sensitive، عن طريق الـ `alias` table.
  - ده **الطريق الوحيد** لتحويل أي اسم خارجي لـ node id: Prometheus labels، container names، IPs، span peer addresses.
- **ليه:**
  - [Confirmed from files] Topology فيه `R1` و`r1`، و`dns` و`dnsmasq`.
  - القاعدة في الـ file: "aliases = node id, container name, every IP".
- **التغيير:** Metrics R2.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-05 · الـ Path function** [Your decision]
- **القرار:**
  - `topology_path(src_node, dst_node)` بترجّع hops مرتبة بالأعمدة دي: `hop_no, link_id, from_node, egress_interface, ingress_interface, to_node, capacity_mbps`.
  - الـ transit nodes لازم تكون routers.
  - أقصر path، مع visited guard.
- **ليه:** الـ metrics والـ probes per-direction.
- **مين:** Raghad (BE-A4b).
- **Blocks?** T-16.

**DEC-06 · Seed validation** [Your decision]
- **القرار:** الـ seed يفشل بصوت عالي لو أي واحدة من دول اتكسرت:
  - IDs unique.
  - interface id = `node:ifname`.
  - الـ IP جوه الـ subnet بتاعه.
  - مفيش IP أو alias متكرر.
  - `interfaces[].link` متطابق مع `links[].a/b`.
  - مفيش interface في أكتر من link.
- **ليه:** [Confirmed from files] نفس الـ checks اللي George عملها (Metrics R1).
- **مين:** Raghad.
- **Blocks?** لأ.

**DEC-07 · `users` و`incidents`: يتأجلوا لـ Phase 2** [Your decision] *(اتغيّر في v1.1)*
- **القرار:** مفيش `users` ولا `incidents` tables في Phase 1. بيتضافوا في Phase 2 كـ schema scripts جديدة (DEC-48).
- **ليه:**
  - مفيش consumer ليهم في Phase 1:
    - الـ login stub بياخد الـ user من env (DEC-30).
    - الـ incidents كلها Phase 2 ([Confirmed from files] Plan §1 "Not in Phase 1").
  - لو اتعملوا دلوقتي، معناها SQL، وscaffolded entities، وtests، وreviews، على columns هتتغير لما JWT والـ incident lifecycle يتصمموا في Phase 2.
  - إضافة table بعدين = script جديد بيتشغل بعد اللي قبله (additive). مفيش أي تأثير على الـ architecture ولا الـ topology tables.
- **التغيير:** Plan BE-A3 (نشيل users وincidents من الـ entity list). القسم 6.
- **مين:** Raghad.
- **Blocks?** لأ. بالعكس، بيقلل الشغل.

**DEC-48 · إدارة تغييرات الـ schema** [Your decision] *(جديد في v1.1)*
- **القرار:**
  - الـ platform schema عبارة عن SQL scripts مرقمة في `/db/platform/`:
    - `001_topology.sql`
    - `002_topology_path.sql`
    - وبعدين scripts Phase 2.
  - الـ Compose بيشغّلهم بالترتيب ([Confirmed from files] DO-9: schema → seed → path function).
  - مفيش EF migrations ولا down scripts.
- **ليه:** طريقة واحدة بسيطة. Phase 2 بتضيف من غير ما تلمس Phase 1.
- **مين:** Raghad، Ali (DO-9).
- **Blocks?** لأ.

### 4.2 Traces

**DEC-08 · Trace data path** [Your decision] (بيأكد [Confirmed from files] Proposal §7 وPlan §3)
- **القرار:**
  - الـ backend بيقرا من Tempo HTTP API بس.
  - مفيش ingest endpoint ولا spans table.
  - R6 اتلغى.
  - Jaeger يبقى fallback adapter.
- **ليه:** components standard، ومن غير storage إضافي.
- **التغيير:** Metrics R5 وOpen items.
- **مين:** Omar يبلّغ George وAli.
- **Blocks?** لأ.

**DEC-09 · الـ traces بتبدأ من checkout** [Your decision]
- **القرار:** service واحدة بس عليها instrumentation.
- **ليه:**
  - [Confirmed from files] Topology: client "not a traced service".
  - Proposal §5: multi-service demo out of scope.
- **التغيير:** Metrics Open item 1 يتقفل.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-10 · Granularity الـ trace record** [Your decision]
- **القرار:** record واحد لكل **DB CLIENT span** (checkout→database). الـ key هو `trace_id + span_id`.
- **ليه:** الـ call ليه path في الـ topology (L5, L2, L3, L6).
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-11 · Fields الـ trace record** [Your decision] *(اتغيّر في v1.1)*
- **القرار:** الـ fields هي: `trace_id`, `span_id`, `start_time`, `from`, `to`, `client_ms`, `server_ms`, `server_ms_source`, `server_ms_status`, `outside_db_ms`. *(FC-2: `server_ms_status` بقى مكان `flags`)*
- **`network_ms` اتشال واتغيّر لـ `outside_db_ms`:**
  - **المعنى:** الوقت اللي الـ DB call قضاه **برا تنفيذ PostgreSQL**. ده بيشمل:
    - network round trip(s)
    - Npgsql driver
    - الـ protocol overhead
    - أي انتظار على الـ client side
  - **الحساب:** `outside_db_ms = client_ms − server_ms`.
  - **النوع:** derived، ومش measurement مباشر للـ network.
  - **امتى بيتحسب:** بس لو `server_ms_status = measured`، يعني القيمة عدّت كل الـ boundary checks في DEC-49. في أي حالة تانية = `null`.
  - مع C (`estimated`) دايماً `null`، لأن الفرق ساعتها هيطلع الـ RTT بالتعريف (circular).
- **ليه:**
  - `client_ms − server_ms` مش network صافي. الـ driver والـ protocol جواه.
  - لو سميناه `network_ms` يبقى بنقدّم estimate على إنه measurement.
  - الاسم الجديد بيقول الحقيقة بالظبط.
  - **دليل الـ network المقاس فعلاً** هو الـ ICMP probes per link، وبيظهر في `/api/links/metrics` و`/api/topology/health`.
  - الـ demo بيربط الاتنين: `outside_db_ms` يزيد **و** latency الـ link يزيد في نفس الوقت.
- **مش في Phase 1:** `dns_ms`، `path_links`، وأي field اسمه `network_ms`.
- **التغيير:**
  - Proposal §4 (contributions wording) و§5.
  - Plan §1 item 4.
  - القسم 5.7.
- **مين:** Raghad (OpenAPI)، Omar.
- **Blocks?** T-04 (الـ freeze). لازم يتقفل قبل Dec 3.

**DEC-12 · قواعد الـ null والقيم غير الصالحة** [Your decision] *(اتعدّل في FC-2)*
- **القرار:**
  1. **`client_ms` غير صالح** (span end < start، أو قيمة ≤ 0، أو مش finite، أو timestamp ناقص):
     - الـ record **ما يطلعش**.
     - بيتعد في `skipped.invalid_span`، وبيتعمل log.
  2. **الـ peer مش قادرين نعمله resolve:** الـ record ما يطلعش، وبيتعد في `skipped.unresolved_peer`.
  3. **`server_ms_source`** دايماً بيقول الـ source المتفعّل (`pg_log` أو `estimated`)، حتى لو القيمة مش متاحة.
  4. **`server_ms_status`** بيشرح حالة القيمة (DEC-49). أي status غير `measured` أو `estimated` معناه `server_ms = null`.
  5. **`outside_db_ms`** بيبقى `null` في كل الحالات ما عدا `server_ms_status = measured`.
  6. **مفيش clamp، ومفيش fallback صامت لـ record بعينه.**
  7. **الـ durations:** ms، float، بدقة 3 أرقام عشرية.
- **ليه:**
  - [Confirmed from files] "Every trace record carries server_ms_source" و"Accuracy is reported per source" (Proposal §7.1).
  - field واحد للـ status بقيم مقفولة أوضح للـ UI وللـ evaluation من flags متفرقة.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-13 · قراءة الـ spans** [Your decision] + [Needs verification]
- **القرار:**
  - الـ DB call = span kind CLIENT ومعاه DB-system attribute.
  - الـ `to` بيتجاب كده: peer address → alias → node → service.
  - أسماء الـ attributes في config.
  - أي span مش قادرين نعمله resolve: نشيله ونعمل log (DEC-12).
  - بعد T-08، Omar يكتب `/contracts/span-attributes.md` من الـ spans الحقيقية. الملف ده فيه كمان **صيغة الـ SQL comment** (DEC-14).
  - BE-A5 لازم يطابقه.
- **ليه:** الـ OTel semantic conventions بتتغير بين الإصدارات (general knowledge).
- **Verify:** V10، V13.
- **مين:** Omar، Raghad.
- **Blocks?** لأ.

**DEC-14 · مصدر الـ server_ms** [Your decision] *(اتعدّل في FC-1)*
- **القرار:**
  1. **per-call `server_ms` ليه مصدرين بس:**
     - **B (`pg_log`)**: measured. بيتفعّل بس لو عدّى معايير الـ spike الخمسة (القسم 7.4).
     - **C (`estimated`)**: الـ fallback.
  2. **A (`pg_stat_statements`) مش مصدر per-call، ومش fallback.** ليه دورين بس:
     - **validation لـ B في الـ spike (المعيار 5):**
       - run معزول فيه 100 call.
       - نقارن **متوسط** B على الـ 100 call بـ Δ`total_exec_time` ÷ Δ`calls` لنفس الـ statement في نفس الـ run.
       - الاتنين متوسطات لنفس مجموعة الـ calls، فالمقارنة صحيحة.
       - لو الفرق أكبر من 20%، يبقى B بيقيس boundary مختلف ولازم يتصلّح قبل ما يتفعّل.
     - **Phase 2:** إحصائية على مستوى window (متوسط وقت الـ DB) جوه الـ evidence، مش قيمة per-call.
  3. **الـ backend مش بيقرا A في Phase 1 خالص.** الـ spike بيقراه يدوي كأداة قياس.
  4. **الاختيار global عن طريق الـ config.** كل record بيقول الـ source والـ status بتوعه.
  5. **Phase 1 مش مستني الـ spike:** C بيتعمل الأول (T-17a)، وB بيتركّب ورا نفس الـ interface لو نجح (T-17b).
- **ليه A مينفعش per-call:**
  - [Confirmed from files] `pg_stat_statements` "aggregate-only" (Proposal §7.1). بيخزّن مجاميع تراكمية لكل statement: `calls` و`total_exec_time`.
  - الفرق بين قراءتين مقسوم على فرق الـ calls = **متوسط** كل تنفيذات الـ statement ده في الـ window.
  - الـ call بتاع الـ trace واحد من N. القيمة تبقى صح بس لو N = 1، وده مش مضمون مع load generator وscrape كل 15 s.
  - لو حطينا المتوسط في record بعينه، نبقى بنألّف قيمة per-call. وده عكس مبدأ "honest data".
  - قاعدة Proposal §7.1 الأصلية ("Use A if within 20% of B") كانت بتفترض إن A ممكن ياخد مكان B per-call، والافتراض ده غلط. عشان كده فضلت الـ 20%، بس بقت check على صحة B.
- **التغيير:**
  - Proposal §7.1، وPlan §3، وPlan §7، وBE-3، وDO-6.
  - قيم `server_ms_source` بقت `pg_log` | `estimated`.
  - `server_ms_window_average` اتشال.
- **مين:**
  - القرار: الـ Architect.
  - Omar: BE-3 / T-09.
  - Ali: PostgreSQL logging config، والـ volume، والـ rotation، والـ disk budget، و`pg_stat_statements` للـ spike (DO-6).
- **Blocks?** **لأ.**

**DEC-15 · Option C** [Your decision]
- **القرار:**
  - RTT = مجموع آخر ICMP RTT لكل link على الـ path. بنستخدم probe الـ a-end (DEC-20).
  - `server_ms = client_ms − RTT`، و`server_ms_status = estimated`.
  - `outside_db_ms = null` (DEC-11).
  - لو أي probe على الـ path فيه `no_data` أو `stale`: `server_ms = null` و`server_ms_status = source_unavailable`.
  - لو الناتج ≤ 0: `server_ms = null` و`server_ms_status = out_of_bounds`.
- **ليه:** [Confirmed from files] Proposal §7.1 بيقول إن الـ estimated "weaker". مش هنعرضه كأنه قياس.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-16 · الـ backend ما يتصلش بالـ demo DB** [Your decision]
- **القرار:** الـ backend بيقرا B بس، عن طريق **read-only** log volume. وA مش بيتقري في Phase 1 (DEC-14).
- **ليه:** عزل كامل. ومفيش traffic من الـ backend على الـ lab.
- **مين:** Omar، Ali.
- **Blocks?** لأ.

**DEC-47 · الـ Trace lookup edge cases** [Your decision] *(جديد في v1.1)*
- **القرار:**

  | الحالة | الرد |
  |---|---|
  | `trace_id` شكله غلط | 400 `validation_failed` |
  | الـ trace مش موجود في Tempo | 404 `unknown_trace` |
  | الـ trace موجود ومفيهوش DB CLIENT spans (مثلاً request على `/products` مش بيعمل query) | **200** و`records: []` و`skipped` |
  | الـ trace موجود، بس كل الـ DB spans اتشالوا (invalid أو unresolved) | **200** و`records: []` و`skipped` بالأعداد |
  | Tempo مش reachable | 503 `upstream_unavailable` |
  | Tempo timeout | 504 `upstream_timeout` |
  | Tempo رجّع error | 502 `upstream_error` |

- **ليه:**
  - "موجود بس فاضي" غير "مش موجود". الـ FE لازم يفرّق بينهم.
  - [Needs verification] الـ trace بيتأخر شوية قبل ما يظهر في Tempo (general knowledge). فـ 404 لـ trace لسه جديد حاجة طبيعية، والـ FE يعمل retry مرة بعد ثواني.
- **Verify:** V16 (Tempo بيرجّع إيه لـ ID مش موجود).
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-49 · توافق حدود التوقيت بين `client_ms` و`server_ms`** [Your decision] *(جديد في FC-2)*
- **التعريفات:**
  - **`client_ms`** = مدة الـ DB CLIENT span من أوله لآخره، زي ما الـ instrumentation في checkout بيسجّلها.
    - [Needs verification] V18: هل الـ span بيشمل فتح الـ connection، أو الانتظار على الـ pool، أو قراءة الـ rows لحد آخرها؟
    - أياً كانت الإجابة، كل ده بيحصل **برا PostgreSQL**. فهو داخل في `outside_db_ms` والتعريف سليم، بس لازم يتوثّق في `span-attributes.md`.
  - **`server_ms` (B)** = مجموع الـ durations اللي PostgreSQL سجّلها لنفس الـ statement، يعني كل الـ entries اللي فيها الـ comment بتاعه (parse وbind وexecute لو اتسجلوا منفصلين). ده وقت جوه الـ server.
    - [Needs verification] V14.
  - الاتنين wall-clock durations على **نفس ساعة الـ host**.
    - [Needs verification] V19: الـ lab على machine واحدة، ومعنى ودقة الـ jsonlog timestamp.
- **قاعدة التوافق:** `server_ms` بيتقبل كـ `measured` بس لو الـ 4 checks دول نجحوا:
  1. **Identity:** الـ log entries متطابقة مع الـ span عن طريق `trace_id + span_id`. ولو V13 طلع إن الـ span الـ current هو الـ parent، بنطابق بالترتيب.
  2. **Uniqueness:** الـ span ليه statement **واحد بالظبط**.
     - الـ demo endpoints في checkout بتبعت statement واحد في كل command.
     - [Needs verification] V20: إعداد الـ batching في EF Core.
  3. **Containment:**
     - `server_end` = الـ timestamp بتاع آخر entry، و`server_start` = `server_end − server_ms`.
     - الشرط: `server_start ≥ span_start − tol` و`server_end ≤ span_end + tol`.
     - `tol` = دقة الـ jsonlog timestamp (V19)، ومفيش أي سماحية غيرها.
  4. **Magnitude:** `0 < server_ms ≤ client_ms`.
- **`server_ms_status`** (قايمة مقفولة):

  | Status | معناه | `server_ms` | `outside_db_ms` |
  |---|---|---|---|
  | `measured` | B عدّى الـ 4 checks | قيمة | `client_ms − server_ms` (دايماً ≥ 0) |
  | `estimated` | C نجح | قيمة | `null` |
  | `unmatched` | مفيش log entry للـ span (B) | `null` | `null` |
  | `ambiguous` | أكتر من statement، أو الـ match مش واضح (B) | `null` | `null` |
  | `out_of_bounds` | Containment أو Magnitude فشل (B)، أو تقدير C ≤ 0 | `null` | `null` |
  | `source_unavailable` | الـ log volume مش متاح (B)، أو الـ probes ناقصة أو stale (C) | `null` | `null` |

- **ليه:**
  - لو طرحنا رقمين مش مقاسين بنفس الحدود، الناتج ملوش معنى.
  - الـ containment check بيضمن إننا بنطرح جزء من الكل، فـ `outside_db_ms` عمره ما هيطلع سالب.
  - أي data ناقصة أو مش متطابقة بتظهر كـ status، مش رقم متخمّن.
  - الإحصائيات في الـ UI وفي Phase 2 بتتحسب على `measured` بس، والـ evaluation بيعد كل status لوحده.
- **التغيير:** القسم 5.7 و5.10 و7.4، وProposal §5 و§7.1، وPlan §1 item 4.
- **مين:** القرار: الـ Architect. التنفيذ: Omar. الـ contract: Raghad، ومراجعة التوافق: Abdaltwab.
- **Blocks?** الـ enum لازم يتجمّد في T-04. التحقق (V13، V14، V18–V20) جوه T-08/T-09، ومش بيوقف حاجة.

### 4.3 Metrics وPrometheus

**DEC-17 · Scrape intervals والـ retention** [Your decision] + [Needs verification]
- **القرار:**
  - **1 s:**
    - router interface counters
    - qdisc drops
    - cAdvisor CPU/mem
    - ICMP hop probes
  - **15 s:** الباقي.
  - **Retention:** 7 أيام explicit. بيتراجع بعد NW-8b.
- **ليه:** الـ 1 s ضروري للـ microbursts ([Confirmed from files] Proposal §8.4).
- **التغيير:** Plan §3، Metrics R2.
- **Verify:** V4، V12.
- **مين:** George.
- **Blocks?** لأ.

**DEC-18 · الـ Metric catalogue = config** [Your decision]
- **القرار:**
  - ملف config، فيه لكل canonical name: الـ metric، والـ labels، والـ PromQL template، والـ window.
  - الـ default هو جدول Metrics R2.
- **ليه:** الأسماء ممكن تختلف على الـ lab، والتعديل يبقى في ملف واحد.
- **مين:** Omar ينفّذ. Ali (DO-7) بيمسك المصدر.
- **Blocks?** لأ.

**DEC-19 · Link utilisation من الـ a-end** [Your decision]
- **القرار:**
  - كل link بيتقاس من الـ interface بتاع الطرف `a`:
    - `tx` = a→b
    - `rx` = b→a
  - `util_pct = bps ÷ (capacity_mbps × 1e6) × 100` لكل اتجاه.
  - `util_pct_max` = أعلى اتجاه.
  - مفيش clamp.
- **ليه:**
  - [Confirmed from files] الطرف `a` في كل الـ 6 links router interface (Topology).
  - node_exporter موجود على الـ routers (Proposal §8.3).
- **التغيير:** Metrics R2.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-20 · Loss وlatency لكل link** [Your decision]
- **القرار:**
  - الـ probe الأساسي = اللي `src_if = link.a`. [Confirmed from files] الستة موجودين في Metrics R3.
  - الـ probe العكسي (L2، L3) بيرجع في `probes[]` كدليل إضافي.
  - `loss_pct`: window = 30 s.
  - `latency_ms`: آخر RTT.
- **ليه:** [Confirmed from files] Metrics R2: "Use a 30 s window".
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-21 · qdisc drops** [Your decision] + [Needs verification]
- **القرار:** `qdisc_drops_per_s` على الـ a-end interface. بيفضل `null` لحد ما الاسم يتأكد.
- **Verify:** V5.
- **مين:** George.
- **Blocks?** لأ.

**DEC-22 · CPU والـ memory** [Your decision]
- **القرار:** cAdvisor تحت NW-8b، الـ owner George. مفيش endpoint في Phase 1 بيستخدمهم.
- **ليه:** [Confirmed from files] Metrics R2. ومحتاجينهم لـ Fault 7 في Phase 2.
- **التغيير:** Plan §2 و§7. Metrics يضيف memory row.
- **Verify:** V3.
- **Blocks?** لأ.

**DEC-23 · قواعد جودة الـ data** [Your decision] *(اتوسّع في v1.1)*
- **القرار:**

  | الحالة | الـ status |
  |---|---|
  | الـ series فاضية | `no_data` |
  | القيمة NaN أو Inf | `no_data` |
  | القيمة المحسوبة سالبة (bps، util، loss، latency) | `no_data` + log |
  | آخر sample أقدم من 5 × scrape interval | `stale` |
  | Prometheus رجّع error للـ query دي بس | `upstream_error` |
  | الـ metric مش موجود في الـ catalogue لسه (زي qdisc قبل V5) | `not_available` |

  - partial response: 200 + status لكل قيمة.
- **ليه:**
  - Prometheus بيرجّع آخر قيمة لحد الـ lookback (general knowledge، V17).
  - القيمة السالبة أكيد غلط في الحساب.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-24 · سلوك الـ HTTP clients** [Your decision]
- **القرار:**
  - timeout: Prometheus 5 s، Tempo 10 s.
  - retry مرة واحدة على connection failure بس.
  - مفيش cache.
  - log للـ query والـ duration.
  - كل ده config.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-25 · ألوان الخريطة والـ data الناقصة** [Your decision] *(اتوسّع في v1.1)*
- **القرار:**
  - **المبدأ: مفيش "ok" من غير دليل كامل. ودليل المشكلة لوحده كفاية.**
  - **الإشارات المطلوبة لكل link:**
    - util الاتجاهين من الـ a-end
    - الـ a-end probe
  - **Link status:**
    1. `critical`: لو **أي** إشارة fresh وصلت:
       - loss ≥ 5%
       - أو util_max ≥ 95%
       - أو الـ probe فشل 100% على الـ window
    2. `warning`: لو أي إشارة fresh وصلت loss > 0 أو util_max ≥ 80%.
    3. `ok`: بس لو **كل** الإشارات المطلوبة موجودة وfresh وتحت حد الـ warning.
    4. `unknown`: أي حالة تانية، يعني فيه إشارة مطلوبة ناقصة أو stale ومفيش دليل مشكلة.
  - **Node status:**
    - `reachable`: probe fresh واحد على الأقل بـ `dst` = الـ node نجح في آخر window.
    - `unreachable`: كل الـ probes الـ fresh اللي `dst` بتاعها الـ node فشلت.
    - `unknown`: مفيش probe fresh.
  - **`reasons[]`** (قايمة مقفولة): `loss`، `utilisation`، `probe_failed`، `no_probe_data`، `no_util_data`، `stale_data`.
  - **Prometheus كله واقع:** 503 أو 504 (DEC-27). الـ FE يرسم الخريطة رمادي.
  - **الـ thresholds:**
    - 95% من [Confirmed from files] Proposal §8.3.
    - 5% من Proposal §8.4.
    - كلها في config.
- **ليه:**
  - "Health colour" مطلوب في FE-4 ([Confirmed from files] Plan §5).
  - الخضرة الكدابة أخطر حاجة في الـ demo.
  - ⚠️ ده **عرض بس**، مش detection. الـ detection في Phase 2.
- **مين:** Omar، Abdaltwab.
- **Blocks?** لأ.

### 4.4 API Contract

**DEC-26 · Conventions** [Your decision]
- **القرار:**
  - snake_case.
  - ISO-8601 UTC.
  - الـ durations بأسماء `*_ms`.
  - prefix `/api/`.
  - الـ version في OpenAPI `info` بس.
- **مين:** Raghad، Omar.
- **Blocks?** T-04.

**DEC-27 · Error model** [Your decision] *(اتوضّح في v1.1)*
- **القرار:** ProblemDetails + `code`:

  | HTTP | `code` |
  |---|---|
  | 400 | `validation_failed`, `invalid_time_range` |
  | 401 | `invalid_credentials` |
  | 404 | `unknown_node`, `unknown_link`, `unknown_trace` |
  | 422 | `no_path` |
  | 500 | `topology_not_loaded`, `internal_error` |
  | 502 | `upstream_error` |
  | 503 | `upstream_unavailable`, `platform_db_unavailable` |
  | 504 | `upstream_timeout` |

- **قاعدة الـ primary upstream:**
  - الـ endpoint **بيفشل** (5xx) بس لو الـ upstream الأساسي بتاعه فشل:
    - topology/health والـ links → Prometheus
    - trace-records → Tempo
    - topology وpaths → platform DB
  - لو upstream ثانوي فشل (مثلاً Prometheus بالنسبة لـ C في trace-records): الـ endpoint بيرجّع 200 والقيم المتأثرة `null`.
- **ليه:** سلوك واحد متوقع في كل الـ endpoints.
- **مين:** Omar.
- **Blocks?** T-04.

**DEC-28 · الـ Endpoints (v1.0 frozen)** [Your decision]: القسم 5.

**DEC-29 · Phase 2 stubs** [Your decision]
- **القرار:**
  - موجودين في OpenAPI بس، tagged `x-phase2`.
  - الـ paths: `/api/incidents`، `/api/uptime`، `/api/mttr`، `/api/sla/reports`، `/api/analysis`.
  - الـ backend مش بينفّذهم.
- **مين:** Raghad.
- **Blocks?** لأ.

**DEC-30 · Login stub** [Your decision]
- **القرار:**
  - user واحد. الـ username والـ password والـ role من env.
  - الـ response بشكل Phase 2.
  - باقي الـ endpoints مفتوحة في Phase 1.
  - **مفيش DB.**
- **ليه:** [Confirmed from files] "fixed-user login stub" (Proposal §7).
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-31 · Limits والـ defaults** [Your decision]
- **القرار:**
  - **trace-records:**
    - الـ default آخر 15 دقيقة.
    - max range 60 دقيقة.
    - `limit` default 20، وmax 100.
  - **range metrics:** max 60 دقيقة، و`step_s` ≥ 1.
  - كله config.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-32 · CORS** [Your decision]
- **القرار:** الـ frontend origin اللي في config بس.
- **ليه:** ناقص من كل الملفات.
- **مين:** Omar، Ali.
- **Blocks?** T-05.

**DEC-33 · Contract-first** [Your decision]
- **القرار:** `/contracts/openapi.yaml` هو المرجع. الـ DTOs مكتوبة باليد ومطابقة له. FE-8 بيمسك الـ drift.
- **مين:** Omar، Raghad، Abdaltwab.
- **Blocks?** لأ.

**DEC-34 · الـ Freeze** [Your decision]
- **القرار:** كل endpoints القسم 5، **ومعاها مصفوفة الـ edge cases (5.10)**، بتتجمد يوم Thu Dec 3.
- **مين:** Raghad، Omar، Abdaltwab.
- **Blocks?** ده T-04.

### 4.5 حاجات بتلمس الـ Lab

**DEC-35 · checkout ↔ database** [Your decision] + [Needs verification]
- **القرار:**
  - الـ connection string على `10.0.6.10` ([Confirmed from files] Topology).
  - الـ DoD بتاع NW-7: الـ counters على L2 وL3 وL6 بتزيد وقت الـ load.
- **ليه:** لو استخدمنا hostname، الـ DNS ممكن يرجّع management IP، وساعتها الـ traffic مش هيعدّي على الـ routers (general knowledge).
- **Verify:** V6.
- **مين:** George، Omar.
- **Blocks?** T-07.

**DEC-36 · DNS في Phase 1** [Your decision]
- **القرار:** DNS برا مسار الـ request في Phase 1، ومفيش `dns_ms`.
- **ليه:** مع الـ connection pooling، الـ lookup مش بيحصل في كل call (general knowledge).
- **التغيير:** Metrics R5.
- **مين:** George.
- **Blocks?** لأ.

**DEC-37 · الـ Management network** [Your decision]
- **القرار:**
  - backend وplatform PG وPrometheus وGrafana وCollector وTempo كلهم على الـ management network.
  - الـ lab containers بتتوصل بيها بس لو محتاجة.
  - الـ lab-check بيتأكد إن interfaces الـ management مش بنفس أسماء Topology.
- **ليه:** [Confirmed from files] Topology header.
- **مين:** Ali، George.
- **Blocks?** لأ.

### 4.6 Platform وEngineering

**DEC-38 · .NET** [Your decision] + [Needs verification]
- **القرار:** .NET 10 (LTS)، والـ SDK والـ images pinned.
- **Verify:** V11.
- **مين:** Omar.
- **Blocks?** T-03.

**DEC-39 · Solution structure** [Your decision]
- **القرار:**
  - 4 projects + `tests/`.
  - `/demo/Checkout` منفصل.
  - مفيش MediatR ولا generic repository ولا AutoMapper.
- **مين:** Omar.
- **Blocks?** T-03.

**DEC-40 · Data access** [Your decision]
- **القرار:**
  - EF Core database-first scaffold، read-only، و`AsNoTracking`.
  - مفيش migrations.
  - الـ path function بـ raw SQL.
  - typed HTTP clients.
- **ليه:** [Confirmed from files] Plan DO-9 وBE-8.
- **مين:** Omar.
- **Blocks?** لأ.

**DEC-41 · Testing** [Your decision] + [Needs verification]
- **القرار:**
  - xUnit.
  - Testcontainers للـ PostgreSQL.
  - recorded fixtures لـ Prometheus وTempo **ولـ PostgreSQL jsonlog lines**.
  - FE-8.
- **Verify:** إن الـ CI runner بيدعم Docker.
- **مين:** Omar، Ali.
- **Blocks?** لأ.

**DEC-42 · Config والـ secrets** [Your decision]
- **القرار:** كل حاجة في env/config، ومعاها `.env.example`. مفيش secrets في الـ repo.
- **مين:** Omar، Ali.
- **Blocks?** لأ.

**DEC-43 · PostgreSQL** [Your decision] + [Needs verification]
- **القرار:** نفس الـ major للاتنين، و≥ 15. لو الـ lab بإصدار ≥ 15، بيفضل زي ما هو.
- **ليه:** [Confirmed from files] B (jsonlog) محتاج 15+ (Proposal §7.1).
- **Verify:** V7.
- **مين:** Ali.
- **Blocks?** T-06.

### 4.7 Contracts بتاعة Phase 2 اللي بتتسلّم في Phase 1

**DEC-44 · Fault ground truth (AI-3)** [Your decision]
- **القرار:**
  - كل fault فيه: `target_interface` + `target_link` (مشتق) + `layer`.
  - الـ layers: `application`، `database`، `dns`، `network`.
  - `cpu_saturation` = `application`.
- **ليه:** [Confirmed from files] Proposal §8.4: "must not blame the network".
- **التغيير:** Proposal §4 و§8.4.
- **مين:** Raghad، George.
- **Blocks?** لأ.

**DEC-45 · Definitions (DEF)** [Your decision]
- **القرار:**
  - uptime = HTTP probe success من client.
  - MTTR = متوسط (`resolved_at − opened_at`).
  - الحساب في Phase 2.
- **مين:** Raghad.
- **Blocks?** لأ.

**DEC-46 · مفيش code لـ Phase 2** [Your decision]
- **القرار:** مفيش interfaces أو placeholders أو tables لـ Phase 2 (DEC-07).
- **مين:** Omar.
- **Blocks?** لأ.

---

## 5. API Contract v1.0 (Phase 1)

[Your decision]. القيم في الأمثلة توضيحية.

| # | Method | URL | الغرض | Phase 1 |
|---|---|---|---|---|
| 1 | GET | `/api/health` | حالة الـ backend والـ dependencies | Must |
| 2 | GET | `/api/topology` | الـ graph الثابت | Must |
| 3 | GET | `/api/topology/health` | ألوان الـ nodes والـ links | Must (FE-4) |
| 4 | GET | `/api/paths?from=&to=` | path بالاتجاه | Must |
| 5 | GET | `/api/links/metrics?link_ids=` | snapshot | Must |
| 6 | GET | `/api/links/{link_id}/metrics/range?start=&end=&step_s=` | trend | Nice (FE-5) |
| 7 | GET | `/api/trace-records?start=&end=&limit=` | trace records | Must |
| 8 | GET | `/api/trace-records/{trace_id}` | records لـ trace واحد | Must |
| 9 | POST | `/api/auth/login` | login stub | Must |

- **Ops endpoint (مش جزء من الـ API contract):** `GET /healthz`. ده liveness بس، بيرجّع 200 طول ما الـ process شغال، ومن غير أي dependency check. Docker `HEALTHCHECK` بيستخدمه (FC-6).
- `/api/health` هو اللي بيوري حالة الـ dependencies، وبيتعمل في T-12.

### 5.1 `GET /api/health`
```json
{ "status": "ok", "time": "2026-12-10T14:00:00Z",
  "components": { "platform_db": "ok", "prometheus": "ok", "tempo": "unavailable",
                  "server_time_source": { "active": "estimated", "status": "ok" } },
  "topology": { "version_label": "v6", "source_hash": "…", "loaded_at": "2026-12-10T13:58:00Z" } }
```
- 200 لو الـ backend والـ platform DB شغالين.
- 503 `platform_db_unavailable` لو الـ platform DB واقعة.
- `server_time_source` بيوضح الـ source الشغال (DEC-14). وبيبقى `unavailable` مثلاً لو log volume بتاع B مش mounted.

### 5.2 `GET /api/topology`
```json
{ "version_label": "v6",
  "nodes": [ { "id": "R1", "type": "router", "services": [],
      "interfaces": [ { "id": "R1:eth0", "ifname": "eth0", "ip": "10.0.2.1", "link_id": "L2" } ] } ],
  "links": [ { "id": "L2", "a": "R1:eth0", "b": "R2:eth0", "capacity_mbps": 10, "subnet": "10.0.2.0/24" } ] }
```
- لو الـ seed فاضي: 500 `topology_not_loaded`.

### 5.3 `GET /api/topology/health`
```json
{ "time": "2026-12-10T14:00:00Z",
  "links": [
    { "link_id": "L3", "status": "critical", "util_pct_max": 12.0, "loss_pct_max": 6.7, "reasons": ["loss"] },
    { "link_id": "L4", "status": "unknown", "util_pct_max": 0.3, "loss_pct_max": null, "reasons": ["no_probe_data"] } ],
  "nodes": [
    { "node_id": "R3", "status": "reachable", "reasons": [] },
    { "node_id": "dns", "status": "unknown", "reasons": ["no_probe_data"] } ] }
```
- القواعد في DEC-25.
- Prometheus واقع: 503، وtimeout: 504.

### 5.4 `GET /api/paths?from=checkout&to=database`
```json
{ "from": "checkout", "to": "database",
  "links": ["L5","L2","L3","L6"], "routers": ["R2","R1","R3"],
  "hops": [ { "hop_no": 1, "link_id": "L5", "from_node": "checkout", "egress_interface": "checkout:eth0",
              "ingress_interface": "R2:eth1", "to_node": "R2", "capacity_mbps": 100 } ] }
```
- 400 لو `from` = `to` أو param ناقص.
- 404 `unknown_node`.
- 422 `no_path`.

### 5.5 `GET /api/links/metrics`
```json
{ "time": "2026-12-10T14:00:00Z", "rate_window_s": 5, "loss_window_s": 30,
  "links": [ { "link_id": "L2", "capacity_mbps": 10, "measured_at": "R1:eth0",
      "directions": [
        { "from_node": "R1", "to_node": "R2", "bps": 8400000, "util_pct": 84.0, "status": "ok" },
        { "from_node": "R2", "to_node": "R1", "bps": 1200000, "util_pct": 12.0, "status": "ok" } ],
      "util_pct_max": 84.0,
      "probes": [
        { "src_if": "R1:eth0", "dst": "R2", "loss_pct": 0.0, "latency_ms": 0.42, "status": "ok" },
        { "src_if": "R2:eth0", "dst": "R1", "loss_pct": null, "latency_ms": null, "status": "stale" } ],
      "qdisc_drops_per_s": null, "qdisc_status": "not_available" } ] }
```
- `link_ids` مش موجود = كل الـ links.
- link مش معروف: 404 `unknown_link`.
- `util_pct_max` بيبقى `null` لو الاتجاهين مفيهمش data.

### 5.6 `GET /api/links/{link_id}/metrics/range` (Nice)
- بيرجّع series لـ `util_pct` في كل اتجاه.
- الـ status لكل نقطة بنفس قواعد DEC-23.
- max 60 دقيقة، و`step_s` ≥ 1.

### 5.7 `GET /api/trace-records`
```json
{ "records": [
    { "trace_id": "4bf92f3577b34da6a3ce929d0e0e4736", "span_id": "00f067aa0ba902b7",
      "start_time": "2026-12-10T14:03:21.512Z", "from": "checkout", "to": "database",
      "client_ms": 12.400, "server_ms": 3.100, "server_ms_source": "pg_log",
      "server_ms_status": "measured", "outside_db_ms": 9.300 },
    { "trace_id": "…", "span_id": "…", "start_time": "…", "from": "checkout", "to": "database",
      "client_ms": 1.020, "server_ms": null, "server_ms_source": "pg_log",
      "server_ms_status": "unmatched", "outside_db_ms": null } ],
  "skipped": { "invalid_span": 0, "unresolved_peer": 0 },
  "truncated": false }
```
- قيم `server_ms_source`: `pg_log` | `estimated`، وموجود دايماً. وقيم `server_ms_status` في DEC-49.
- **مفيش records في الـ range:** 200 و`records: []`.
- Tempo واقع: 503 أو 504 أو 502.
- لو Prometheus واقع والـ source C: الرد 200 و`server_ms_status = source_unavailable`.

### 5.8 `GET /api/trace-records/{trace_id}`
```json
{ "trace_id": "4bf92f3577b34da6a3ce929d0e0e4736",
  "records": [],
  "skipped": { "invalid_span": 0, "unresolved_peer": 0 } }
```
- بنفس record schema اللي في 5.7.
- الحالات كلها في DEC-47: 400 / 404 / 200 فاضي / 5xx.

### 5.9 `POST /api/auth/login`
- **Request:** `{ "username": "...", "password": "..." }`
- **Response:**
  ```json
  { "access_token": "…", "token_type": "stub", "user": { "username": "demo", "role": "admin" } }
  ```
- credentials غلط: 401 `invalid_credentials`.

### 5.10 Edge-case matrix (جزء من الـ contract المتجمد)

| # | الحالة | الـ Endpoints | السلوك |
|---|---|---|---|
| E1 | الـ topology مش متعملها seed | topology، topology/health، paths، links | 500 `topology_not_loaded` |
| E2 | الـ platform DB واقعة | health | 503. وباقي الـ topology-based endpoints كمان 503 `platform_db_unavailable` |
| E3 | Prometheus مش reachable / timeout | topology/health، links/metrics، range | 503 `upstream_unavailable` / 504 `upstream_timeout` |
| E4 | series ناقصة | نفس الـ endpoints | 200. القيمة `null` والـ status `no_data` |
| E5 | series قديمة | نفس الـ endpoints | 200. الـ status `stale` |
| E6 | probe data ناقصة لـ link أو node | topology/health | 200، و`unknown` إلا لو فيه دليل مشكلة (DEC-25) |
| E7 | قيمة metric محسوبة سالبة / NaN | links، health | `no_data` + log |
| E8 | Tempo مش reachable / timeout / error | trace-records (الاتنين) | 503 / 504 / 502 |
| E9 | `trace_id` شكله غلط | trace by id | 400 `validation_failed` |
| E10 | trace مش موجود | trace by id | 404 `unknown_trace` |
| E11 | trace موجود ومفيهوش DB spans | trace by id | 200 و`records: []` |
| E12 | DB span الـ duration بتاعه غلط | trace-records | الـ record بيتشال و`skipped.invalid_span++` |
| E13 | peer مش متعمله resolve | trace-records | الـ record بيتشال و`skipped.unresolved_peer++` |
| E14 | مفيش log entry، أو الـ match مش واضح، أو الـ source مش متاح | trace-records | `server_ms = null`، والـ status = `unmatched` / `ambiguous` / `source_unavailable`، و`outside_db_ms = null` |
| E15 | `server_ms > client_ms`، أو فترة الـ server برا فترة الـ span | trace-records | `server_ms = null`، و`server_ms_status = out_of_bounds`، و`outside_db_ms = null` |
| E16 | *(اتشال في FC-1: A مش per-call)* | — | — |
| E17 | الـ source = C | trace-records | `server_ms_status = estimated` (أو `source_unavailable` / `out_of_bounds`)، و`outside_db_ms = null` دايماً |
| E18 | time range غلط أو أكبر من الحد | trace-records، range | 400 `invalid_time_range` |

---

## 6. Database Schema Baseline (Platform PostgreSQL)

[Your decision]. الـ SQL الفعلي بتكتبه Raghad (BE-A3).

| Table | Columns | Constraints |
|---|---|---|
| `node` | `id` text, `type` text | PK(id)، CHECK type IN (router, host) |
| `interface` | `id` text, `node_id`, `ifname` text, `ip` inet | PK(id)، FK node، UNIQUE(ip)، UNIQUE(node_id, ifname)، CHECK id = node_id ‖ ':' ‖ ifname |
| `link` | `id` text, `a_interface_id`, `b_interface_id`, `capacity_mbps` int, `subnet` cidr NULL | PK(id)، FK interface ×2، كل طرف UNIQUE، CHECK a ≠ b، CHECK capacity > 0 |
| `service` | `name` text, `node_id` | PK(name)، FK node |
| `alias` | `alias` text, `node_id` | PK(alias)، FK node |
| `topology_meta` | `version_label` text NULL, `source_hash` text, `loaded_at` timestamptz | صف لكل seed |

- **مفيش `users` ولا `incidents` في Phase 1** (DEC-07). Phase 2 بيضيفهم كـ scripts جديدة (DEC-48).
- القاعدة "interface مش في أكتر من link" بيتحقق منها الـ seed (DEC-06).
- الـ PKs والـ UNIQUEs كفاية كـ indexes.
- **Demo DB (instance منفصل):**
  - `products` و`orders`.
  - plain SQL init، والـ owner Omar.
  - `pg_stat_statements` متفعّل.
  - logging config بتاع B (القسم 7.4).
  - مفيش EF migrations.

---

## 7. Integration Design

### 7.1 Layers

| Layer | مسؤوليته |
|---|---|
| **Domain** | Node/Interface/Link/Service، InterfaceId، enums، حساب الـ utilisation، قواعد الـ status (DEC-25)، قواعد الـ trace record: `outside_db_ms`، و`server_ms_status`، والـ boundary checks (DEC-11، DEC-12، DEC-49) |
| **Application** | TopologyService، PathService، LinkMetricsService، TopologyHealthService، TraceRecordService. والـ ports: ITopologyRepository، IPathFinder، IMetricsReader، ITraceReader، IServerTimeSource |
| **Infrastructure** | PlatformDbContext، PathFinder، PrometheusClient + catalogue، TempoClient، `EstimatedServerTimeSource` (C)، `PgLogServerTimeSource` (B) |
| **Api** | Endpoints، DTOs، ProblemDetails، login stub، CORS، composition root |

### 7.2 Prometheus flow
1. نجيب الـ links والـ interfaces من الـ DB.
2. query **واحدة** لكل canonical metric، بـ regex على الـ labels. القيم جاية من الـ DB بس.
3. الـ endpoints:
   - [Confirmed from files] `/api/v1/query_range` (Metrics R2).
   - [Needs verification] `/api/v1/query` للـ instant (general knowledge).
4. الـ labels بتتحول لـ node ids بالـ alias. أي device مش في الـ topology بيتشال.
5. الـ staleness عن طريق `timestamp(<metric>)` ([Needs verification] general knowledge، V17).

**Catalogue mapping** ([Confirmed from files] Metrics R2، والاستخدام [Your decision]):

| Canonical | Prometheus metric | استخدامه في Phase 1 |
|---|---|---|
| `tx_bps` / `rx_bps` | `node_network_transmit_bytes_total` / `node_network_receive_bytes_total` | utilisation |
| `loss_pct` | `probe_success` | link metrics، health |
| `latency_ms` | `probe_icmp_duration_seconds{phase="rtt"}` | link metrics، health، Option C |
| `qdisc_drops` | [Needs verification] V5 | link metrics |
| `cpu_pct` / mem | `container_cpu_usage_seconds_total` / [Needs verification] | مش مستخدم |
| — (A) | `pg_stat_statements` | **مش مستخدم في الـ backend.** بيتقري يدوي في الـ spike بس (المعيار 5) |
| `dns_lookup_s`، `uptime_pct`، `container_up`، `carrier` | زي Metrics R2 | Phase 2 / nice |

### 7.3 Tempo flow
1. search بـ `service.name = checkout` في الـ range.
2. نجيب كل trace.
3. نستخرج الـ DB CLIENT spans.
4. نطبّق قواعد الصلاحية (DEC-12).
5. resolve لـ `to` بالـ alias.
6. `client_ms` = مدة الـ span.
7. `server_ms` من `IServerTimeSource`.
8. الـ boundary checks (DEC-49)، وبعدها `server_ms_status` و`outside_db_ms`.

- [Needs verification] الـ endpoints، وشكل الـ response، والـ TraceQL، والرد على ID مش موجود: V8، V16.

### 7.4 server_ms: تصميم B والـ spike (T-09) *(اتعدّل في FC-1 وFC-2)*

**إزاي B بيشتغل** [Your decision]:
1. **الـ comment:**
   - checkout بيحط comment في أول كل SQL بالشكل ده: `/* pathlens trace_id=<32 hex> span_id=<16 hex> */`.
   - الصيغة دي بتاعتنا، وموثقة في `span-attributes.md`.
2. **الـ mechanism:**
   - command interceptor في EF Core بيعدّل نص الـ SQL قبل التنفيذ.
   - [Needs verification] الـ interceptors (general knowledge). V13.
3. **مين الـ span_id:**
   - لو الـ DB span هو الـ current وقت الـ interceptor (V13): الـ `span_id` = الـ DB span، والـ match بيبقى 1:1.
   - لو لأ: الـ comment بيحمل `trace_id` + رقم ترتيبي للـ command جوه الـ trace. والـ match بالترتيب الزمني جوه نفس الـ trace.
   - **لو عدد الـ statements ما يساويش عدد الـ DB spans في الـ trace: `server_ms_status = ambiguous`.**
4. **الـ logging:**
   - PostgreSQL بيكتب jsonlog مع `log_min_duration_statement = 0` ([Confirmed from files] Proposal §7.1).
   - [Needs verification] الـ settings المطلوبة (زي إن jsonlog محتاج الـ logging collector) والـ rotation، من docs الـ version المتثبتة. V14.
5. **`server_ms` (B):**
   - مجموع كل الـ duration entries اللي PostgreSQL كتبها للـ statement ده.
   - [Needs verification] مع الـ extended protocol ممكن parse/bind/execute يطلعوا entries منفصلة، والـ comment ممكن ما يظهرش في كلهم. V14.
   - القيمة بتتقبل بس لو عدّت الـ boundary checks في DEC-49.
6. **القراءة:**
   - الـ backend بيقرا ملفات الـ log من **read-only volume**، وبس الملفات اللي جوه الـ time range المطلوب.
   - بيعمل parse لكل JSON line، ويطلّع الـ comment والـ duration.
   - مفيش cache في Phase 1.
7. **الـ rotation:** لازم يحفظ **60 دقيقة على الأقل**، لأن ده أقصى range (DEC-31)، وجوه الـ disk budget اللي Ali يحدده.
8. **الأمان:** الـ logs فيها نص الـ SQL. ده demo data بس، والـ volume read-only. مفيش secrets.

**الـ Spike (T-09، Omar + Ali، لحد Dec 10)**:

| خطوة | إيه | بيقيس |
|---|---|---|
| S1 | 100 call والـ logging **مقفول** | baseline: p50 وp95 لـ `client_ms` |
| S2 | نفس الـ 100 call والـ logging **مفتوح** | overhead |
| S3 | مطابقة كل DB span بالـ log، وتطبيق checks الـ DEC-49 | match rate، وتوزيع الـ statuses |
| S4 | bytes/statement × معدل الـ load بتاع الـ demo | حجم الـ log في الساعة، وتظبيط الـ rotation |
| S5 | parse لـ 60 دقيقة logs | زمن القراءة |
| S6 | run معزول: reset لـ `pg_stat_statements`، وبعدين نفس الـ 100 call، وبعدين Δ`total_exec_time` ÷ Δ`calls` لنفس الـ statement (لو V15 نجح) | متوسط B مقابل متوسط A: الفرق جوه 20%؟ |

**معايير نجاح B** (لازم الخمسة) [Your decision]:
1. ≥ 95% من الـ DB spans طلعوا `measured`، يعني اتطابقوا وعدّوا checks الـ DEC-49.
2. الـ logging بيزوّد p50 بتاع `client_ms` بـ 10% بالكتير.
3. الـ rotation بيحفظ 60 دقيقة على الأقل جوه الـ disk budget.
4. قراءة 60 دقيقة logs تحت الـ demo load بتاخد 1 s بالكتير.
5. متوسط B جوه 20% من متوسط A على نفس الـ run (S6).
   - لو `pg_stat_statements` مش متاح (V15)، المعيار ده بيتسجّل "not evaluated" في الـ decision note.
   - وساعتها B يقدر يتفعّل بالأربعة التانيين.

**النتيجة:**
- **B نجح:** `server_time_source = pg_log`، والـ fallback هو C.
- **B فشل:** `server_time_source = estimated` (C). وB ممكن يتراجع تاني بعد Dec 24 (N-4) بعد ما سبب الفشل يتصلّح.
- **A مش بيدخل الـ runtime في أي حالة** (DEC-14).
- القرار والأرقام بيتكتبوا في decision note (BE-3 DoD).

**ليه مش بيوقف Phase 1:**
- T-10 (Tempo reader) مستقل.
- T-17a بيطلع بـ C.
- T-17b بيغيّر الـ source بالـ config بس.

---

## 8. تحسينات Proactive

| # | التحسين | الأثر | الحالة |
|---|---|---|---|
| P1 | `outside_db_ms` (derived) + `server_ms_status`، والـ network evidence من الـ probes | الـ contribution الأساسي يبان في Phase 1، **من غير ما نقول على estimate إنه measurement** | **في الـ baseline** |
| P2 | `GET /api/topology/health`، وقاعدة "no green without evidence" | لحظة الـ demo، وبتحقق FE-4 | **في الـ baseline** |
| P3 | قياس كل الـ links من الـ a-end | الـ host links بتتقاس في الاتجاهين | **في الـ baseline** |
| P4 | Range endpoint لـ L2/L3 | الـ congestion بيبان جوه الـ app | **Nice #1** |
| P5 | `GET /api/trace-records/{trace_id}/context`: الـ path + metrics كل hop وقت الـ trace | الـ trace مرسوم على الـ topology، مع دليل الـ network جنب `outside_db_ms`. ونموذج أولي للـ evidence builder | **Nice #2** (additive بعد الـ freeze) |
| P6 | ICMP probe end-to-end من netns بتاع checkout لـ `10.0.6.10` (src=checkout، dst=database) | RTT حقيقي للـ path، فـ C يبقى أدق، ودليل network مباشر للـ DB call | **Should**: Ali (DO-5c). من غير تغيير في Topology |

---

## 9. Verification Checklist

دي checks على **قيم**. القرارات نفسها مش بتتغير.

| # | إيه | مين | إزاي | المتوقع | لو مختلف |
|---|---|---|---|---|---|
| V1 | الـ interface labels | George | `count by (node, device) (node_network_transmit_bytes_total)` | `node` = ids أو aliases، و`device` فيها eth0..eth3 | catalogue config |
| V2 | الـ probe labels | Ali | `count by (src, src_if, dst) (probe_success)` | 8 series (Metrics R3) | config |
| V3 | أسماء cAdvisor | George | `count by (name) (container_cpu_usage_seconds_total)` | الأسماء في الـ aliases | mapping في config (Topology ثابت) |
| V4 | الـ scrape intervals | George | Prometheus UI → Status → Targets | 1 s للـ set بتاع DEC-17 | `prometheus.yml` |
| V5 | اسم الـ qdisc metric | George | صفحة `/metrics` بتاعة node_exporter على router، ونبحث عن "qdisc" | الاسم والـ labels | config |
| V6 | الـ DB traffic بيعدّي على الـ routers | George | وقت الـ load: `rate(node_network_transmit_bytes_total{node="R1",device="eth1"}[5s]) * 8` | بيزيد | routing / connection |
| V7 | PostgreSQL | Ali | `SELECT version();` و`SHOW shared_preload_libraries;` | ≥ 15 وفيه `pg_stat_statements` | config الـ demo DB |
| V8 | Tempo | Ali | الـ image tag + search على synthetic span | search شغال | TempoClient |
| V9 | Collector endpoint | Ali | `.env.example` | الـ protocol والـ port | env |
| V10 | الـ span attributes | Omar | trace حقيقي في Tempo | DB CLIENT span + peer | config + `span-attributes.md` |
| V11 | .NET 10 LTS | Omar | official .NET support policy | LTS | الـ pin |
| V12 | الـ retention | George | الـ flag في Prometheus command | 7 أيام | Compose |
| V13 | الـ current span وقت الـ EF interceptor | Omar | في الـ spike: نسجّل الـ span id اللي في الـ interceptor ونقارنه بالـ DB span في Tempo | نفس الـ span، أو الـ parent | span_id ولا ordinal (7.4) |
| V14 | شكل الـ PostgreSQL jsonlog | Omar + Ali | docs الـ version المتثبتة + نشوف lines حقيقية في الـ spike | الـ settings، والـ fields، وأنهي entries فيها duration والـ comment | parser config |
| V15 | `pg_stat_statements` متاح للـ spike | Ali | `SHOW shared_preload_libraries;` + التأكد إن الـ extension موجودة في الـ demo DB | متاح | لو مش متاح: المعيار 5 = "not evaluated" |
| V16 | Tempo مع ID مش موجود | Omar | في T-10: نطلب ID عشوائي | الـ HTTP status اللي Tempo بيرجّعه | الـ mapping لـ 404 |
| V17 | الـ lookback و`timestamp()` | Omar | في T-14: نوقف exporter ونراقب | القيمة بتفضل لحد الـ lookback | الـ stale rule |
| V18 | الـ DB CLIENT span بيغطي إيه بالظبط | Omar | في T-08/T-09: نقارن start/end بتوع الـ span بـ timestamps الـ log، ونجرّب query بترجع rows كتير | توثيق: هل فتح الـ connection والـ pool وقراءة الـ rows جوه الـ span ولا برّاه | بيتكتب في `span-attributes.md`، والتعريف نفسه مش بيتغير |
| V19 | host واحد + معنى ودقة الـ jsonlog timestamp | Omar + Ali | الـ Compose والـ host، وlines حقيقية في الـ spike | ساعة واحدة، والـ timestamp = وقت نهاية الـ statement | قيمة `tol` في DEC-49 |
| V20 | statement واحد في كل command | Omar | إعداد الـ EF Core batching في checkout + الـ log في الـ spike | entry group واحد لكل span | إعداد checkout |

---

## 10. التعديلات المطلوبة على الـ Docs

- **الحالة:** اتطبّقت على نسخ الـ Project (Dec 1). نقلها للـ team masters والـ repo لسه **Pending**.
- القايمة الكاملة موجودة في `claude/PathLens Doc Sync and Freeze Checklist.md`. لكل تعديل: الرقم، والـ section، والنص الحالي، والنص الجديد، ومين يطبّقه، وهل بيوقف الـ freeze.
- كل تعديل ليه حالتين: نسخة الـ Project، والـ team master/repo. التانية بتتعلّم **Synced** بس لما صاحبها ينقلها فعلاً ويتراجع.
- **Topology.yaml: مفيش أي تغيير.**

---

## 11. Phase 1 Task List (مترتبة بالـ dependencies)

الـ gates: Thu Dec 3، Dec 10، Dec 17، Dec 24. والـ freeze من Dec 26 لـ Dec 30 ([Confirmed from files] Plan §4).

**T-01 · نبعت الـ baseline للفريق وتتعدّل الـ docs** (Omar · Dec 1–2)
- **إيه:** نبعت v1.1 ونحوّل القسم 10 لـ issues على الـ board.
- **ليه:** الكل يشتغل على نفس القرارات.
- **Inputs:** الملف ده.
- **Test:** كل owner أكّد إنه استلم.
- **DoD:** الـ issues اتفتحت.

**T-02 · الـ verification checks** (George / Ali · Dec 2–3)
- **إيه:** V1–V9، وV12، وV15.
- **ليه:** يملا الـ config بقيم حقيقية.
- **Inputs:** الـ lab شغال.
- **Test:** كل check ليه نتيجة مكتوبة.
- **DoD:** `/docs/verification.md`.

**T-03 · Backend skeleton** (BE-1 · Dec 3)
- **إيه:** 4 projects + tests + `/healthz` (liveness، FC-6) + Dockerfile، حسب الـ Backend Implementation Guidelines §18.
- **Inputs:** DEC-38، DEC-39، DO-2.
- **Test:** build في الـ CI، والـ container يقوم، والـ health يرجّع 200.
- **DoD:** [Confirmed from files] "Builds in CI and runs in a container".

**T-04 · OpenAPI v1.0 freeze** (BE-A2 · Dec 3)
- **إيه:** الـ Architect كتب الـ candidate (`claude/PathLens OpenAPI v1.0.yaml`)، وفيه القسم 5 كامل ومصفوفة الـ edge cases (5.10).
- **المراجعة:** Raghad بتراجع التوافق مع الـ schema والـ data، وAbdaltwab بيراجع التوافق مع الـ frontend.
- **Omar:** بيحط الملف في `/contracts/openapi.yaml` ويسجّل الـ approval.
- **Inputs:** الـ candidate + ملاحظات المراجعة.
- **Test:** Prism بيعمل mock لكل endpoint، ومعاه أمثلة لـ E4، وE6، وE10، وE11، وE15. والـ FE client بيتولّد.
- **DoD:** v1.0 frozen.

**T-05 · Cross-cutting** (Dec 4–5)
- **إيه:** config، ProblemDetails + `code`، snake_case، CORS، logging.
- **Inputs:** DEC-26، DEC-27، DEC-32، DEC-42.
- **Test:** unit tests لكل error code وللـ CORS.
- **DoD:** أي exception بيطلع ProblemDetails.

**T-06 · Demo DB init** (Dec 4–5)
- **إيه:** `products` و`orders` و`pg_stat_statements`، والـ jsonlog logging config قابل للتشغيل والقفل.
- **Inputs:** DEC-43، V7، V14.
- **Test:** بيشتغل على DB فاضية، والـ logs بتطلع.
- **DoD:** اتعمل merge وAli ضمّه.

**T-07 · Checkout v0** (BE-2a · Dec 6)
- **إيه:** endpoints، وEF Core، وconnection على `10.0.6.10`.
- **Inputs:** T-06، DEC-35.
- **Test:** محلياً، وبعدين NW-7 + V6.
- **DoD:** الـ image اتسلّم Dec 6، وV6 نجح.

**T-08 · Checkout OTel + SQL comment + span contract** (BE-2b · Dec 8–10)
- **إيه:** OTLP، و`service.name=checkout`، والـ interceptor بالـ comment (7.4)، و`span-attributes.md`.
- **Inputs:** V9، DEC-13.
- **Test:** الـ spans في Tempo، والـ comment ظاهر في الـ PostgreSQL log، وV13.
- **DoD:** [Confirmed from files] "spans visible in Tempo"، والـ contract اتسلّم لـ Raghad.

**T-09 · server_ms spike** (BE-3 · Dec 10، timeboxed)
- **إيه:** S1–S6 (القسم 7.4).
- **Inputs:** T-06، T-08، V13، V14، V15، V18–V20.
- **Test:** جدول الأرقام + المعايير الخمسة + توزيع الـ `server_ms_status`.
- **DoD:**
  - decision note اتعمله merge، وفيه: B اتفعّل ولا C.
  - الـ config اتسلّم لـ Ali (DO-6).
  - **لو مخلصش في الـ timebox: الـ fallback = C، وB يتأجل لبعد Dec 24.**

**T-10 · Tempo reader** (BE-5 part 1 · Dec 10)
- **إيه:** spike على الـ API، وبعدين TempoClient + record builder (`client_ms` + قواعد DEC-12).
- **Inputs:** V8، T-08 أو BE-A5.
- **Test:**
  - `client_ms` = مدة الـ span.
  - span بـ duration غلط بيتشال.
  - V16.
- **DoD:** [Confirmed from files] "Back-end prints a trace record".

**T-11 · Platform DB access** (Dec 11–15)
- **إيه:** scaffold للـ topology tables + repositories + alias resolution.
- **Inputs:** BE-A3 (من غير users/incidents) + BE-A4a.
- **Test:** 7 nodes، 12 interfaces، 6 links ([Confirmed from files] Metrics R1). و`r1` و`dnsmasq` بيتحولوا صح.
- **DoD:** الـ tests خضرا.

**T-12 · Topology endpoint + health DB check** (BE-8 part 1 · Dec 17)
- **Test:** الـ JSON مطابق للـ yaml، وE1، وE2.
- **DoD:** [Confirmed from files] "UI map reads real topology".

**T-13 · Login stub** (Dec 17)
- **Test:** 200، و401، والـ role من env.
- **DoD:** الـ FE بيعمل login.

**T-14 · Prometheus foundation** (BE-4a · Dec 17–19)
- **إيه:** PrometheusClient + catalogue + DEC-23.
- **Inputs:** DO-7 v1، V1، V2، V4، V5.
- **Test:** fixtures، ونوقف exporter نشوف `stale`/`no_data`، ونجرّب قيمة سالبة تطلع `no_data`، وV17.
- **DoD:** الـ queries شغالة على الـ lab.

**T-15 · Link metrics + topology health** (BE-4b · Dec 22–24)
- **Inputs:** T-12، T-14، DEC-19، DEC-20، DEC-25.
- **Test:**
  - iperf3 على L2 → `critical`.
  - netem loss 5% على R1:eth1 → L3 `critical`.
  - نوقف probe → `unknown` (مش `ok`).
  - نوقف Prometheus → 503.
  - الأرقام مطابقة لـ Grafana.
- **DoD:** [Confirmed from files] "L2 and L3 utilisation returned"، والخريطة بتتلوّن.

**T-16 · Paths** (BE-8 part 2 · Dec 22–24)
- **Inputs:** BE-A4b، DEC-05.
- **Test:** الـ 3 paths + edge cases.
- **DoD:** [Confirmed from files] checkout→database = L5, L2, L3, L6 + R2, R1, R3.

**T-17a · trace-records endpoints بـ C** (BE-5 part 2a · Dec 22–23)
- **إيه:** `EstimatedServerTimeSource` + الـ endpoints 7 و8 + E8–E18.
- **Inputs:** T-10، T-14، T-16، DEC-11، DEC-12، DEC-15، DEC-47.
- **Test:**
  - كل حالات 5.10 الخاصة بالـ traces.
  - مع C: `outside_db_ms` دايماً null.
  - statuses بتاعة C: `estimated` و`source_unavailable` و`out_of_bounds`.
- **DoD:** الـ endpoints شغالة على Tempo الحقيقي.

**T-17b · B (`PgLogServerTimeSource`)** (BE-5 part 2b · Dec 24، بس لو T-09 فعّل B)
- **إيه:** قراءة الـ log، والـ match، وchecks الـ DEC-49.
- **Inputs:** T-09، DO-6 (الـ volume).
- **Test:**
  - fixtures لكل status: `measured` و`unmatched` و`ambiguous` و`out_of_bounds` و`source_unavailable`.
  - netem delay على L3 → `outside_db_ms` يزيد، و`server_ms` يفضل ثابت، و`latency_ms` بتاع L3 يزيد.
  - stress على الـ DB → `server_ms` يزيد.
  - E14 وE15.
- **DoD:** [Confirmed from files] الـ record فيه `client_ms` و`server_ms` و`server_ms_source`، ومعاهم `server_ms_status` و`outside_db_ms`. لو T-09 اختار C، T-17b بيتقفل من غير شغل.

**T-18 · Contract compliance + failure tests** (BE-A6 / FE-8 · Dec 24)
- **Test:** contract tests، ونقفل Prometheus مرة وTempo مرة، ونتأكد من مصفوفة 5.10 كلها.
- **DoD:** الـ CI أخضر.

**T-19 · E2E + demo script** (BE-7 + FE-7 · Dec 26–30)
- **إيه:** سيناريو القسم 2 على clean machine.
- **DoD:** [Confirmed from files] "Script passes cleanly".

**Nice-to-have** (بالترتيب، وبس لو الـ Musts ماشية):
1. N-1: range endpoint (P4).
2. N-2: trace context (P5).
3. N-3: C يستخدم الـ end-to-end probe (P6).
4. N-4: B بعد Dec 24، لو T-09 أجّله.

**Ongoing (BE-6):** الـ reviews، والـ gate كل خميس، واعتماد AI-1 وAI-3 كـ contracts.

---

## 12. Change log (v1.0 → v1.1)

| # | البند | v1.0 | v1.1 | السبب |
|---|---|---|---|---|
| 1 | DEC-11، 5.7، القسم 2، P1، C19 | `network_ms = client_ms − server_ms` | **`outside_db_ms`** (derived). null مع C ومع الفرق السالب. دليل الـ network بييجي من الـ probes | الفرق ده جواه driver وprotocol، مش network صافي. مينفعش estimate يتسمى measurement |
| 2 | DEC-12 | null rules بس | قواعد الـ invalid spans، و`server_exceeds_client`، و`server_ms_window_average`، و`skipped` *(الـ flags دي اتشالت بعدين في FC-1 وFC-2)* | تعريف واضح للقيم الغلط والسالبة |
| 3 | DEC-14، 7.4، T-09، T-17 | B primary مباشرة | B **مشروط** بـ 4 معايير قابلة للقياس. الـ 20% بقى بيحدد جودة الـ fallback. T-17 اتقسم (a = C، b = المختار). الـ spike timeboxed | correlation وoverhead وvolume وparsing مخاطر حقيقية. ومفيش experiment يوقف Phase 1 |
| 4 | DEC-15 | C بيدي network_ms | C: `outside_db_ms = null`، و`server_ms = null` لو probe ناقص | منع الـ circularity |
| 5 | DEC-07، القسم 6، BE-A3 | users وincidents minimal في Phase 1 | **اتأجلوا لـ Phase 2** | مفيش consumer، وشغل على columns هتتغير |
| 6 | DEC-48 (جديد) | — | schema scripts مرقمة | عشان Phase 2 تضيف من غير ما تلمس Phase 1 |
| 7 | DEC-25، 5.3 | thresholds + `unknown` لو مفيش data | قاعدة "no green without evidence"، وreasons مقفولة، والـ node status بـ `unknown` | سلوك واضح لما الـ probes تكون ناقصة |
| 8 | DEC-23 | no_data / stale / NaN | + القيم السالبة + `upstream_error` + `not_available` | edge cases |
| 9 | DEC-27 | error codes | + قاعدة primary vs secondary upstream | سلوك متسق في كل الـ endpoints |
| 10 | DEC-47 (جديد)، 5.8 | — | trace مش موجود = 404. موجود من غير DB spans = 200 فاضي | التفريق بين "مش موجود" و"فاضي" |
| 11 | 5.10 (جديد) | — | مصفوفة E1–E18 جزء من الـ contract | consistency بين الـ spec والـ backend |
| 12 | 5.1 | — | `server_time_source` في الـ health | يبان الـ source الشغال |
| 13 | القسم 9 | V1–V12 | + V13–V17 | تحقق الـ spike والـ edge cases |
| 14 | القسم 10 | — | Proposal §4 contributions، وBE-3 DoD، وPlan §7، وDO-6 | يعكس التغييرات |
| — | **مش اتغيّر** | | الـ architecture، والـ topology handling، والـ a-end measurement، والـ endpoints، والـ conventions، وعزل الـ demo DB، وكل القرارات التانية | |

### Final corrections قبل الـ freeze (FC)

| # | البند | قبل | بعد | السبب |
|---|---|---|---|---|
| FC-1 | DEC-14، DEC-16، 7.1، 7.2، 7.4، E16، T-17b | A كان fallback per-call ومعاه flag | **A مش per-call خالص.** بقى validation في الـ spike (المعيار 5)، وwindow statistic في Phase 2. وقيم `server_ms_source` بقت `pg_log` / `estimated` | المتوسط مينفعش يتحط في record واحد على إنه قيمته |
| FC-2 | DEC-11، DEC-12، DEC-15، **DEC-49 (جديد)**، 5.7، 5.10، 7.3، V18–V20 | `flags` + قواعد clamp | **`server_ms_status`** (6 قيم) + 4 boundary checks. `outside_db_ms` بيتحسب بس مع `measured` | لازم نتأكد إن الرقمين ليهم نفس الحدود قبل ما نطرح واحد من التاني |
| FC-3 | القسم 10، الـ header | جدول ملخّص | ملف منفصل فيه النص حرف بحرف، وكله Pending | التعديلات ما اتطبقتش على الـ docs لسه |
| FC-4 | الـ header | — | الأدوار: القرار المعماري للـ Architect، ومراجعة الـ contract والتوافق لـ Raghad وAbdaltwab، والتنفيذ والـ approval process لـ Omar | توضيح المسؤوليات |
| FC-5 | الـ header، T-04 | Raghad بتكتب الـ OpenAPI | **الـ Architect (Technical Project Lead) بيكتب الـ OpenAPI** وبيملك ترتيب الـ tasks والـ standards. Raghad وAbdaltwab بيراجعوا التوافق | قرار الـ Backend Lead بتوضيح الملكية |
| FC-6 | §5، T-03 | T-03 كان بيعمل `/api/health` (liveness) | **`/healthz`** liveness منفصل عن الـ contract. `/api/health` الكامل بيتعمل في T-12 | `/api/health` بيرجّع 503 لو الـ DB واقعة. فالـ container والـ skeleton لازم يكون ليهم liveness check مش معتمد على الـ dependencies |
