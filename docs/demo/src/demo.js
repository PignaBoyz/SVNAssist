'use strict';
/* =====================================================================
   SVNAssist - demo interattiva. Tutto e' simulato in memoria.
   Organizzazione:  utilita' -> dati di esempio -> diff -> stato (S)
   -> livello "svn" simulato -> AI -> view model -> render -> azioni
   La presentazione guidata e l'avvio per i visitatori sono in guide.js; l'inglese dei testi simulati in lang-en.js.
   ===================================================================== */

// ---------- utilita' ----------
const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => Array.from(r.querySelectorAll(s));
const esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
// Un'attesa vale solo per lo stato in cui e' nata: con "Ricomincia" le operazioni a meta' si fermano invece di toccare lo stato nuovo.
const sleep = ms => { const s0 = S; return new Promise(r => setTimeout(() => { if (S === s0) r(); }, ms)); };
const pad = n => String(n).padStart(2, '0');
const fmtDate = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
const WC = 'C:\\dev\\Acme.Shop';
const USER = 'andre';
const GH_MODELS = 'https://models.github.ai/inference/chat/completions';
const base = p => p.split('\\').pop();
const parentDir = p => { const i = p.lastIndexOf('\\'); return i < 0 ? '.' : p.slice(0, i); };
const fwd = p => p.replace(/\\/g, '/');
const L = (it, en) => __mockBridge.getLang() === 'en' ? en : it;

// ---------- contenuti dei file di esempio ----------
const T = {};
T.orderBase = `using System;
using System.Linq;

namespace Acme.Shop.Core.Services
{
    public class OrderService
    {
        private readonly IInventoryService _inventory;

        public OrderService(IInventoryService inventory)
        {
            _inventory = inventory;
        }

        public decimal CalculateTotal(Order order)
        {
            return order.Lines.Sum(l => l.Price * l.Quantity);
        }
    }
}`;
T.orderMod = `using System;
using System.Linq;
using Acme.Shop.Core.Models;

namespace Acme.Shop.Core.Services
{
    public class OrderService
    {
        private readonly IInventoryService _inventory;

        public OrderService(IInventoryService inventory)
        {
            _inventory = inventory;
        }

        public decimal CalculateTotal(Order order)
        {
            var subtotal = order.Lines.Sum(l => l.Price * l.Quantity);
            if (order.Coupon == null)
                return subtotal;

            // a coupon can never bring the total below zero
            return Math.Max(0, order.Coupon.Apply(subtotal));
        }
    }
}`;
T.cartBase = `using Microsoft.AspNetCore.Mvc;

namespace Acme.Shop.Web.Controllers
{
    public class CartController : Controller
    {
        private readonly OrderService _orders;

        public CartController(OrderService orders) => _orders = orders;

        public IActionResult Index()
        {
            var order = _orders.GetCurrent(User);
            return View(order);
        }
    }
}`;
T.cartMod = `using Microsoft.AspNetCore.Mvc;

namespace Acme.Shop.Web.Controllers
{
    public class CartController : Controller
    {
        private readonly OrderService _orders;

        public CartController(OrderService orders) => _orders = orders;

        public IActionResult Index()
        {
            var order = _orders.GetCurrent(User);
            return View(order);
        }

        [HttpPost]
        public IActionResult ApplyCoupon(string code)
        {
            var ok = _orders.TryApplyCoupon(User, code);
            TempData["Coupon"] = ok ? "Coupon applied" : "Invalid coupon";
            return RedirectToAction(nameof(Index));
        }
    }
}`;
T.checkoutBase = `using Microsoft.AspNetCore.Mvc;

namespace Acme.Shop.Web.Controllers
{
    public class CheckoutController : Controller
    {
        private readonly PaymentGateway _gateway;

        public CheckoutController(PaymentGateway gateway) => _gateway = gateway;

        [HttpPost]
        public IActionResult Pay(PaymentRequest request)
        {
            var result = _gateway.Charge(request);
            return result.Success ? RedirectToAction("Done") : View("Error");
        }
    }
}`;
T.checkoutConf = `using Microsoft.AspNetCore.Mvc;

namespace Acme.Shop.Web.Controllers
{
    public class CheckoutController : Controller
    {
        private readonly PaymentGateway _gateway;

        public CheckoutController(PaymentGateway gateway) => _gateway = gateway;

        [HttpPost]
        public IActionResult Pay(PaymentRequest request)
        {
<<<<<<< .mine
            var result = _gateway.Charge(request, retries: 3);
            _log.Info($"Payment {request.OrderId}: {result.Success}");
=======
            var result = _gateway.ChargeAsync(request).GetAwaiter().GetResult();
>>>>>>> .r125
            return result.Success ? RedirectToAction("Done") : View("Error");
        }
    }
}`;
T.checkoutMerged = `using Microsoft.AspNetCore.Mvc;

namespace Acme.Shop.Web.Controllers
{
    public class CheckoutController : Controller
    {
        private readonly PaymentGateway _gateway;

        public CheckoutController(PaymentGateway gateway) => _gateway = gateway;

        [HttpPost]
        public IActionResult Pay(PaymentRequest request)
        {
            var result = _gateway.ChargeAsync(request, retries: 3).GetAwaiter().GetResult();
            _log.Info($"Payment {request.OrderId}: {result.Success}");
            return result.Success ? RedirectToAction("Done") : View("Error");
        }
    }
}`;
T.checkoutUpstream = T.checkoutBase.replace('var result = _gateway.Charge(request);', 'var result = _gateway.ChargeAsync(request).GetAwaiter().GetResult();');
T.payBase = `namespace Acme.Shop.Core.Services
{
    public class PaymentGateway
    {
        public PaymentResult Charge(PaymentRequest request)
        {
            // old synchronous integration
            return LegacyClient.Send(request.Amount, request.CardToken);
        }
    }
}`;
T.payNew = `using System.Net.Http;
using System.Threading.Tasks;

namespace Acme.Shop.Core.Services
{
    public class PaymentGateway
    {
        private readonly HttpClient _http;

        public PaymentGateway(HttpClient http) => _http = http;

        public async Task<PaymentResult> ChargeAsync(PaymentRequest request, int retries = 3)
        {
            for (var i = 0; i < retries; i++)
            {
                var res = await _http.PostAsJsonAsync("/v2/charges", request);
                if (res.IsSuccessStatusCode)
                    return await res.Content.ReadFromJsonAsync<PaymentResult>();
            }
            return PaymentResult.Failed;
        }
    }
}`;
T.legacyBase = `namespace Acme.Shop.Core.Services
{
    [Obsolete("Usare OrderService.CalculateTotal")]
    public static class LegacyPriceCalculator
    {
        public static decimal Total(decimal[] prices)
        {
            decimal t = 0;
            foreach (var p in prices) t += p;
            return t;
        }
    }
}`;
T.couponNew = `namespace Acme.Shop.Core.Models
{
    public class Coupon
    {
        public string Code { get; set; }
        public decimal Percent { get; set; }
        public DateTime ExpiresOn { get; set; }

        public decimal Apply(decimal subtotal)
        {
            if (DateTime.UtcNow > ExpiresOn)
                return subtotal;
            return subtotal - subtotal * Percent / 100m;
        }
    }
}`;
T.cshtmlBase = `@model Acme.Shop.Core.Models.Order

<h2>Il tuo carrello</h2>
<table class="table">
@foreach (var l in Model.Lines)
{
  <tr><td>@l.Name</td><td>@l.Quantity</td><td>@l.Price</td></tr>
}
</table>`;
T.invBase = `namespace Acme.Shop.Core.Services
{
    public interface IInventoryService
    {
        int Available(string sku);
        void Reserve(string sku, int qty);
    }

    public class InventoryService : IInventoryService
    {
        private readonly IStockRepository _repo;
        public InventoryService(IStockRepository repo) => _repo = repo;

        public int Available(string sku) => _repo.GetQty(sku);
        public void Reserve(string sku, int qty) => _repo.Decrease(sku, qty);
    }
}`;
T.progBase = `var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();

var app = builder.Build();
app.UseStaticFiles();
app.MapDefaultControllerRoute();
app.Run();`;
T.orderModel = `namespace Acme.Shop.Core.Models
{
    public class Order
    {
        public int Id { get; set; }
        public List<OrderLine> Lines { get; set; } = new();
        public Coupon Coupon { get; set; }
    }
}`;
T.notes = `TODO (local notes)
- ask Marco about the coupon format
- check expiry dates in UTC
- add tests for Coupon.Apply`;
T.export = `param([string]$Out = ".\\orders.csv")
Get-Content .\\data\\orders.json | ConvertFrom-Json | Export-Csv $Out -NoTypeInformation
Write-Host "Exported to $Out"`;
T.sln = `Microsoft Visual Studio Solution File, Format Version 12.00
Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Acme.Shop.Core", "Core\\Acme.Shop.Core.csproj", "{1}"
Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Acme.Shop.Web", "Web\\Acme.Shop.Web.csproj", "{2}"
EndProject`;

// ---------- diff unificato (LCS sulle righe) ----------
function lcsOps(a, b) {
  const n = a.length, m = b.length;
  const dp = Array.from({ length: n + 1 }, () => new Int32Array(m + 1));
  for (let i = n - 1; i >= 0; i--) for (let j = m - 1; j >= 0; j--)
    dp[i][j] = a[i] === b[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
  const ops = []; let i = 0, j = 0;
  while (i < n && j < m) {
    if (a[i] === b[j]) { ops.push({ t: ' ', s: a[i] }); i++; j++; }
    else if (dp[i + 1][j] >= dp[i][j + 1]) { ops.push({ t: '-', s: a[i++] }); }
    else { ops.push({ t: '+', s: b[j++] }); }
  }
  while (i < n) ops.push({ t: '-', s: a[i++] });
  while (j < m) ops.push({ t: '+', s: b[j++] });
  return ops;
}
function unifiedHunks(a, b, ctx = 3) {
  const ops = lcsOps(a, b), ch = [];
  ops.forEach((o, i) => { if (o.t !== ' ') ch.push(i); });
  if (!ch.length) return '';
  const groups = []; let s = ch[0], e = ch[0];
  for (let k = 1; k < ch.length; k++) { if (ch[k] - e <= 2 * ctx + 1) e = ch[k]; else { groups.push([s, e]); s = e = ch[k]; } }
  groups.push([s, e]);
  const out = [];
  for (const [gs, ge] of groups) {
    const from = Math.max(0, gs - ctx), to = Math.min(ops.length - 1, ge + ctx);
    let os = 0, ns = 0;
    for (let i = 0; i < from; i++) { if (ops[i].t !== '+') os++; if (ops[i].t !== '-') ns++; }
    let oc = 0, nc = 0; const lines = [];
    for (let i = from; i <= to; i++) { const o = ops[i]; if (o.t !== '+') oc++; if (o.t !== '-') nc++; lines.push(o.t + o.s); }
    out.push(`@@ -${oc === 0 ? os : os + 1},${oc} +${nc === 0 ? ns : ns + 1},${nc} @@`, ...lines);
  }
  return out.join('\n');
}
const lines = t => (t == null || t === '' ? [] : t.split('\n'));
function mkDiff(path, a, b, revOld, revNew, ctx = 3) {
  const hunks = unifiedHunks(lines(a), lines(b), ctx);
  if (!hunks) return '';
  const p = fwd(path);
  const o = a == null ? '(nonexistent)' : `(revision ${revOld})`;
  const n = b == null ? '(nonexistent)' : (revNew ? `(revision ${revNew})` : '(working copy)');
  return `Index: ${p}\n${'='.repeat(67)}\n--- ${p}\t${o}\n+++ ${p}\t${n}\n${hunks}\n`;
}

// ---------- stato dell'applicazione ----------
let S;
function F(path, st, base_, text, it, en) { return { path, st, base: base_, text, it, en }; }

function freshFiles() {
  return [
    F('Acme.Shop.sln', 'N', T.sln, T.sln),
    F('Core\\Models\\Coupon.cs', 'A', null, T.couponNew, 'la classe Coupon', 'the Coupon class'),
    F('Core\\Models\\Order.cs', 'N', T.orderModel, T.orderModel),
    F('Core\\Services\\InventoryService.cs', 'N', T.invBase, T.invBase),
    F('Core\\Services\\LegacyPriceCalculator.cs', 'D', T.legacyBase, null, 'il vecchio calcolatore prezzi', 'the legacy price calculator'),
    F('Core\\Services\\OrderService.cs', 'M', T.orderBase, T.orderMod, 'il calcolo del totale con coupon', 'order total with coupon support'),
    F('Core\\Services\\PaymentGateway.cs', 'R', T.payBase, T.payNew, 'il gateway di pagamento (ora asincrono)', 'the payment gateway (now async)'),
    F('Web\\Controllers\\CartController.cs', 'M', T.cartBase, T.cartMod, "l'azione ApplyCoupon nel carrello", 'the ApplyCoupon cart action'),
    Object.assign(F('Web\\Controllers\\CheckoutController.cs', 'C', T.checkoutBase, T.checkoutConf, 'il checkout (conflitto con la r125)', 'checkout (conflict with r125)'), { cfl: { kind: 'update', old: 124, neu: 125 } }),
    F('Web\\Program.cs', 'N', T.progBase, T.progBase),
    // conflitti ad albero (rinomina/cancellazione in conflitto): nessuna versione da scegliere, si segnano risolti tutti insieme
    Object.assign(F('Core\\Services\\TaxHelper.cs', 'C', T.invBase, T.invBase, 'TaxHelper (cancellato sul server, modificato da te)', 'TaxHelper (deleted on the server, edited by you)'), { tree: true }),
    Object.assign(F('Web\\Helpers\\PriceFormatter.cs', 'C', T.invBase, T.invBase, 'PriceFormatter (rinominato sul server, modificato da te)', 'PriceFormatter (renamed on the server, edited by you)'), { tree: true }),
    F('Web\\Views\\Cart\\Index.cshtml', '!', T.cshtmlBase, null, 'la vista del carrello', 'the cart view'),
    F('docs\\notes.txt', '?', null, T.notes, 'gli appunti su coupon e scadenze', 'notes about coupons and expiry'),
    F('tools\\export-orders.ps1', '?', null, T.export, 'lo script di esportazione ordini', 'the order export script'),
    Object.assign(F('Web\\obj', '?', null, null), { dir: true }),
  ];
}

// Scenario dei visitatori: poche modifiche e nessun problema aperto. Il conflitto arriva dopo, con SVN Update.
T.cartGuide = T.cartMod.replace('return View(order);', 'return View("Cart", order);');
function guideFiles() {
  const same = (p, t) => F(p, 'N', t, t);
  return [
    same('Acme.Shop.sln', T.sln), same('Core\\Models\\Order.cs', T.orderModel), same('Core\\Services\\InventoryService.cs', T.invBase),
    same('Core\\Services\\PaymentGateway.cs', T.payBase), same('Web\\Controllers\\CheckoutController.cs', T.checkoutBase), same('Web\\Program.cs', T.progBase), same('Web\\Views\\Cart\\Index.cshtml', T.cshtmlBase),
    F('Core\\Models\\Coupon.cs', 'A', null, T.couponNew, 'la classe Coupon', 'the Coupon class'),
    F('Core\\Services\\OrderService.cs', 'M', T.orderBase, T.orderMod, 'il calcolo del totale con coupon', 'order total with coupon support'),
    F('Web\\Controllers\\CartController.cs', 'M', T.cartBase, T.cartGuide, "l'azione ApplyCoupon nel carrello", 'the ApplyCoupon cart action'),
    F('docs\\notes.txt', '?', null, T.notes, 'gli appunti su coupon e scadenze', 'notes about coupons and expiry'),
  ];
}

function seedLog() {
  const d = (days, h, m) => { const x = new Date(); x.setDate(x.getDate() - days); x.setHours(h, m, 0, 0); return x; };
  const H = (p, a, b, r) => mkDiff(p, a, b, r - 1, r);
  return [
    { rev: 124, author: 'lbianchi', date: d(1, 17, 42), msg: 'Corregge arrotondamento IVA nel riepilogo ordine', paths: [{ a: 'M', p: '/trunk/Core/Services/OrderService.cs' }],
      diff: H('Core\\Services\\OrderService.cs', 'return Math.Round(total, 1);', 'return Math.Round(total, 2, MidpointRounding.AwayFromZero);', 124) },
    { rev: 123, author: 'mrossi', date: d(2, 11, 5), msg: 'Aggiunge log delle richieste di pagamento', paths: [{ a: 'M', p: '/trunk/Core/Services/PaymentGateway.cs' }, { a: 'A', p: '/trunk/Core/Logging/PaymentLog.cs' }],
      diff: H('Core\\Services\\PaymentGateway.cs', 'public PaymentResult Charge(PaymentRequest r)\n{\n    return LegacyClient.Send(r.Amount, r.CardToken);\n}', 'public PaymentResult Charge(PaymentRequest r)\n{\n    PaymentLog.Write(r);\n    return LegacyClient.Send(r.Amount, r.CardToken);\n}', 123) + '\n' + H('Core\\Logging\\PaymentLog.cs', null, 'public static class PaymentLog\n{\n    public static void Write(PaymentRequest r) => File.AppendAllText("pay.log", r.OrderId + "\\n");\n}', 123) },
    { rev: 122, author: 'andre', date: d(4, 9, 30), msg: 'Refactoring InventoryService: usa IStockRepository', paths: [{ a: 'M', p: '/trunk/Core/Services/InventoryService.cs' }],
      diff: H('Core\\Services\\InventoryService.cs', 'private readonly SqlConnection _db;\npublic InventoryService(SqlConnection db) => _db = db;', 'private readonly IStockRepository _repo;\npublic InventoryService(IStockRepository repo) => _repo = repo;', 122) },
    { rev: 121, author: 'gverdi', date: d(6, 15, 12), msg: 'Aggiorna dipendenze NuGet e versione .NET', paths: [{ a: 'M', p: '/trunk/Core/Acme.Shop.Core.csproj' }, { a: 'M', p: '/trunk/Web/Acme.Shop.Web.csproj' }],
      diff: H('Core\\Acme.Shop.Core.csproj', '<TargetFramework>net6.0</TargetFramework>', '<TargetFramework>net8.0</TargetFramework>', 121) },
    { rev: 120, author: 'mrossi', date: d(9, 10, 1), msg: 'Aggiunge pagina carrello', paths: [{ a: 'A', p: '/trunk/Web/Views/Cart/Index.cshtml' }, { a: 'M', p: '/trunk/Web/Controllers/CartController.cs' }],
      diff: H('Web\\Views\\Cart\\Index.cshtml', null, T.cshtmlBase, 120) },
    { rev: 119, author: 'andre', date: d(12, 16, 55), msg: 'Rimuove codice morto dal checkout', paths: [{ a: 'M', p: '/trunk/Web/Controllers/CheckoutController.cs' }],
      diff: H('Web\\Controllers\\CheckoutController.cs', 'var tmp = new List<string>();\nreturn View();', 'return View();', 119) },
    { rev: 118, author: 'lbianchi', date: d(15, 8, 20), msg: 'Import iniziale della solution Acme.Shop', paths: [{ a: 'A', p: '/trunk/Acme.Shop.sln' }],
      diff: H('Acme.Shop.sln', null, T.sln, 118) },
  ];
}

function fillerLog() {
  const au = ['lbianchi', 'mrossi', 'andre', 'gverdi'], msgs = ['Aggiorna la documentazione', 'Corregge un refuso nei messaggi', 'Piccolo refactoring dei servizi', 'Aggiunge test per il carrello', 'Aggiorna le dipendenze', 'Migliora i log di errore', 'Sistemazione degli stili della pagina ordini'], out = [];
  for (let r = 117; r >= 50; r--) { if (r === 112 || r === 114 || r === 116) continue;   // revisioni del ramo feature-payments
    const d = new Date(); d.setDate(d.getDate() - (16 + (117 - r))); d.setHours(9 + (r % 8), (r * 7) % 60, 0, 0); out.push({ rev: r, author: au[r % 4], date: d, msg: msgs[r % msgs.length], paths: [{ a: 'M', p: '/trunk/docs/CHANGELOG.md' }], diff: mkDiff('docs\\CHANGELOG.md', '- voce ' + (r - 1), '- voce ' + (r - 1) + '\n- voce ' + r, r - 1, r) }); }
  return out;
}
function freshEnv() {
  return { svn: true, ghInstalled: true, winget: true, tortoise: false, gh: true, copilotRuntime: false, claudeInstalled: true, claudeLogin: true, anthropicKey: false, failFirst: false, bigDiff: false, colleague: false };
}
function freshSettings() {
  return { aiprovider: 'auto', claudemodel: 'claude-sonnet-5-5', anthropicapikey: '', copilotmodel: 'default', aiendpoint: GH_MODELS, aiapikey: '', aimodel: 'openai/gpt-4o-mini', defaultlanguage: 'auto', workingcopypath: '' };
}
function freshVM() {
  return { statusAuto: true, autoDetected: false, lang: null, view: 'tree', collapsed: {}, wcPath: '', showInput: true, statusMsg: 'Caricamento in corso...', err: false, aiMsg: '', branch: '', files: [], header: 'Changes', diffVisible: false, diffTitle: '', diffContent: '', commitMsg: '', aiBusy: false, trace: [], dl: null, loading: false };
}
function freshLVM() {
  return { path: '', limit: 50, canMore: false, msg: 'Inserisci il percorso della working copy e premi Carica log.', entries: [], sel: null, diff: '', merge: null };
}
function freshState(mode) {
  const s = {
    mode,
    vsInstalled: true, restarting: false,
    solution: { name: 'Acme.Shop', dir: WC, inWc: true },
    env: freshEnv(), settings: freshSettings(),
    sess: { svnPrompted: false, aiPrompted: false },   // flag "una volta per sessione" (si azzerano con "Riavvia VS")
    files: mode === 'guide' ? guideFiles() : freshFiles(), ign: { '.': ['*.suo', '.vs'], 'Web': ['bin'] }, ignBase: { '.': ['*.suo', '.vs'], 'Web': ['bin'] },
    log: seedLog().concat(fillerLog()), headRev: 124, wcRev: 124, branch: 'trunk', recentMsgs: ['feat(coupon): aggiunge il calcolo del totale con coupon\n\nIl totale dell\'ordine applica ora il coupon prima dell\'IVA, con scadenza e importo minimo.\nOrderService espone ApplyCoupon; il carrello mostra lo sconto applicato.\nRefs #482', "fix(iva): corregge l'arrotondamento dell'IVA\n\nL'arrotondamento avveniva per riga invece che sul totale: differenze di un centesimo nelle fatture.", 'chore(deps): aggiorna le dipendenze', 'refactor(checkout): estrae la validazione dell\'indirizzo\n\nLa logica era duplicata in CheckoutController e CartController.\nOra vive in AddressValidator, con i suoi test.\n\nBREAKING CHANGE: ICheckoutValidator richiede un AddressValidator nel costruttore.', 'docs: aggiorna le istruzioni di installazione'],
    scn: mode === 'guide' ? 'guide' : 0, simStep: 0, cmd: [],
    ui: { menu: null, sub: false, open: [], active: null, statusOpen: false, logOpen: false, buf: {}, selFile: null, panelOpen: false, view: 'dock', seOpen: false, prereq: false, diffs: [] },
    vm: freshVM(), lvm: freshLVM(),
    az: { on: false, wiz: null, sug: [], pick: false, target: '', linkRev: true, comment: false, st: {}, branch: { role: 'none', id: 0 } },
    watch: { pending: false, last: 0, fire: 0, note: '' },
    f: { svnPromptDone: false, svnPromptChoice: null, wcLoaded: false, aiNone: false, aiPromptShown: false, optionsSaved: false },
    wiz: freshWiz(), toasts: [], pending: {}, prq: { snap: null, feedback: '', init: false, busy: false },
  };
  return s;
}

// ---------- livello "svn" simulato ----------
function logCmd(c) { S.cmd.push(c); if (S.cmd.length > 80) S.cmd.shift(); }
async function svn(cmd, ms = 450) {
  logCmd('svn ' + cmd);
  await sleep(ms);
  if (!S.env.svn) throw new Error('Impossibile trovare svn.exe: il sistema non riesce a trovare il file specificato.');
}
function isVersioned(f) { return f.st !== '?'; }
function propDirs() { return Object.keys(S.ign).filter(d => (S.ign[d] || []).join('|') !== (S.ignBase[d] || []).join('|')); }
function statusList() {
  const list = S.files.filter(f => f.st !== 'N').map(f => ({ path: f.path, st: f.st, dir: !!f.dir, prop: false }));
  propDirs().forEach(d => { if (!list.some(x => x.path === d)) list.push({ path: d, st: 'M', dir: true, prop: true }); });
  return list.sort((a, b) => (a.path === '.' ? -1 : b.path === '.' ? 1 : a.path.toLowerCase().localeCompare(b.path.toLowerCase())));
}
const fileBy = p => S.files.find(f => f.path === p);
function propDiff(d) {
  const a = S.ignBase[d] || [], b = S.ign[d] || [];
  const p = fwd(d);
  return `Index: ${p}\n${'='.repeat(67)}\n--- ${p}\t(revision ${S.wcRev})\n+++ ${p}\t(working copy)\n\nProperty changes on: ${p}\n${'_'.repeat(67)}\nModified: svn:ignore\n## -${a.length === 0 ? 0 : 1},${a.length} +${b.length === 0 ? 0 : 1},${b.length} ##\n` + lcsOps(a, b).map(o => o.t + o.s).join('\n') + '\n';
}
function fileDiffText(path, ctx = 3) {
  const f = fileBy(path);
  if (!f) return S.ign[path] !== undefined && propDirs().includes(path) ? propDiff(path) : '';
  if (f.dir) return propDirs().includes(path) ? propDiff(path) : '';
  switch (f.st) {
    case 'M': case 'R': case 'C': return mkDiff(f.path, f.base, f.text, S.wcRev, null, ctx);
    case 'A': return mkDiff(f.path, null, f.text, S.wcRev, null, ctx);
    case 'D': return mkDiff(f.path, f.base, null, S.wcRev, null, ctx);
    default: return '';
  }
}
function wcDiffText() {   // svn diff dell'INTERA working copy (solo file versionati)
  let out = S.files.filter(f => ['M', 'A', 'D', 'C', 'R'].includes(f.st) && !f.dir).map(f => fileDiffText(f.path)).join('\n');
  propDirs().forEach(d => { out += '\n' + propDiff(d); });
  return out.trim();
}
function svnAdd(path) {
  const f = fileBy(path); if (!f || f.st !== '?') throw new Error('svn: E200009: Could not add \'' + path + '\'');
  f.st = 'A'; logCmd('A         ' + fwd(path));
}
function svnDelete(path) {
  const f = fileBy(path);
  if (!f) { throw new Error(`svn: E165001: Impossibile eliminare '${fwd(path)}': la cartella ha modifiche locali (usare --force)`); }
  if (f.dir && f.st !== '?') throw new Error(`svn: E165001: Impossibile eliminare la cartella '${fwd(path)}' (usare --force)`);
  if (f.st === 'A') { S.files = S.files.filter(x => x !== f); }
  else { f.st = 'D'; f.text = null; }
  logCmd('D         ' + fwd(path));
}
function svnRevert(path) {
  const f = fileBy(path);
  if (!f) { if (propDirs().includes(path)) { S.ign[path] = (S.ignBase[path] || []).slice(); logCmd("Reverted '" + fwd(path) + "'"); return; } return; }
  if (f.st === 'A') { f.st = '?'; }                       // un file Added torna unversioned (il file resta su disco)
  else { f.st = 'N'; f.text = f.base; if (f.dir) f.dir = true; }
  logCmd("Reverted '" + fwd(path) + "'");
}
function pickSide(t, side) {
  const out = []; let st = 0;
  for (const l of t.split('\n')) {
    if (l.startsWith('<<<<<<<')) { st = 1; continue; }
    if (l.startsWith('=======') && st === 1) { st = 2; continue; }
    if (l.startsWith('>>>>>>>') && st === 2) { st = 0; continue; }
    if (st === 0 || st === side) out.push(l);
  }
  return out.join('\n');
}
function svnResolve(path, mode = 'working') {
  const f = fileBy(path);
  if (mode === 'working' && /^<<<<<<< /m.test(f.text || '')) throw new Error('Il file contiene ancora i marcatori di conflitto (<<<<<<<, =======, >>>>>>>). Sistemalo a mano e rimuovili, oppure scegli di tenere la versione locale o quella del server.');
  if (mode === 'mine-full') f.text = pickSide(f.text, 1); else if (mode === 'theirs-full') f.text = pickSide(f.text, 2); else if (mode === 'base') f.text = f.base;
  f.st = f.text === f.base ? 'N' : 'M'; delete f.merged; delete f.tree; S.ui.buf[path] = undefined;
  logCmd(`svn resolve --accept ${mode} "${fwd(path)}"`); logCmd("Resolved conflicted state of '" + fwd(path) + "'");
}
function svnIgnore(path) {
  const d = parentDir(path), name = base(path);
  if (!S.ign[d]) { S.ign[d] = []; S.ignBase[d] = []; }
  if (!S.ign[d].includes(name)) S.ign[d].push(name);
  const f0 = fileBy(path);
  if (f0 && f0.st === '?') S.files = S.files.filter(x => x.path !== path && !x.path.startsWith(path + '\\'));
  logCmd(`property 'svn:ignore' set on '${fwd(d)}'`);
}
function svnCommit(paths, message) {
  const errs = [];
  const sel = paths.map(p => ({ p, f: fileBy(p) }));
  for (const { p, f } of sel) {
    if (f && f.st === '?') errs.push(`svn: E200009: Could not commit: '${fwd(p)}' is not under version control`);
    else if (f && f.st === 'C') errs.push(`svn: E155015: Aborting commit: '${fwd(p)}' remains in conflict`);
    else if (f && f.st === '!') errs.push(`svn: E155010: The node '${fwd(p)}' was not found.`);
  }
  if (errs.length) throw new Error(errs[0]);
  const rev = S.headRev + 1, changedPaths = [], diffs = [], pr = '/' + S.branch;
  for (const { p, f } of sel) {
    if (!f) { if (propDirs().includes(p)) { diffs.push(propDiff(p)); changedPaths.push({ a: 'M', p: pr + (p === '.' ? '' : '/' + fwd(p)) }); S.ignBase[p] = (S.ign[p] || []).slice(); } continue; }
    const d = fileDiffText(p); if (d) diffs.push(d.replace(/\(revision \d+\)\n\+\+\+/, `(revision ${rev - 1})\n+++`).replace(/\(working copy\)/, `(revision ${rev})`));
    changedPaths.push({ a: f.st === 'R' ? 'R' : f.st, p: pr + '/' + fwd(p) });
    if (f.st === 'D') S.files = S.files.filter(x => x !== f);
    else { f.st = 'N'; f.base = f.text; }
  }
  S.headRev = rev; S.wcRev = rev;
  S.log.unshift({ rev, author: USER, date: new Date(), msg: message, paths: changedPaths, diff: diffs.join('\n') });
  logCmd(`Committed revision ${rev}.`);
  return rev;
}

// ---------- update: modifiche in arrivo da un collega ----------
function inc(rev, author, msg, paths, diff) { return { rev, author, date: new Date(), msg, paths, diff }; }
// Guida: tre revisioni dei colleghi in arrivo. L'elenco si vede nell'anteprima di SVN Update, poi svnUpdate le applica. Non toccano i file che stai modificando.
function guideIncoming() {
  if (S.incoming) return S.incoming;
  const at = m => new Date(Date.now() - m * 60000), h = S.headRev, sub = (f, a, b) => f.base.replace(a, b), pre = '/' + S.branch + '/';
  const iv = fileBy('Core\\Services\\InventoryService.cs'), order = fileBy('Core\\Models\\Order.cs'), ck = fileBy('Web\\Controllers\\CheckoutController.cs');
  const customer = 'namespace Acme.Shop.Core.Models\n{\n    public class Customer { public string Email { get; set; } }\n}';
  S.incoming = [
    { author: 'mrossi', msg: 'InventoryService: la giacenza non puo\' essere negativa', date: at(55), files: [[iv.path, sub(iv, '=> _repo.GetQty(sku);', '=> Math.Max(0, _repo.GetQty(sku));')]] },
    { author: 'gverdi', msg: 'Aggiunge Customer e CustomerEmail sull\'ordine', date: at(38), files: [['Core\\Models\\Customer.cs', customer], [order.path, sub(order, 'public int Id { get; set; }', 'public int Id { get; set; }\n        public string CustomerEmail { get; set; }')]] },
    { author: 'lbianchi', msg: 'Checkout: pagina dedicata quando il pagamento non riesce', date: at(12), files: [[ck.path, sub(ck, 'View("Error")', 'View("PaymentFailed")')]] },
  ].map((e, i) => ({ ...e, rev: h + 1 + i, paths: e.files.map(([p]) => ({ a: fileBy(p) ? 'M' : 'A', p: pre + fwd(p) })) }));
  S.headRev = h + S.incoming.length; S.env.colleague = true;
  return S.incoming;
}
const INCOMING_AI = () => L('• mrossi: la quantità disponibile in magazzino non può più risultare negativa.\n• gverdi: ogni ordine ha ora l\'email del cliente (nuova classe Customer).\n• lbianchi: se il pagamento non riesce si apre una pagina dedicata, al posto dell\'errore generico.',
  '• mrossi: the stock quantity can no longer be negative.\n• gverdi: every order now has the customer\'s email (new Customer class).\n• lbianchi: when a payment fails, a dedicated page opens instead of the generic error.');
function incOpen() { guideIncoming(); S.vm.inc = { state: 'idle' }; render(); }
async function incSummarize() { const i = S.vm.inc; if (!i) return; i.state = 'loading'; render(); await sleep(1500); if (S.vm.inc === i) { i.state = 'done'; render(); } }

// Azure DevOps simulato: organizzazione, progetto e due work item di esempio
const AZ_ORG = 'https://dev.azure.com/acme';
const azItems = () => [['User Story', 482, L('Coupon sconto nel carrello', 'Discount coupons in the cart')], ['Bug', 517, L('Il totale ignora la scadenza del coupon', 'The total ignores the coupon expiry date')]]
  .map(([type, id, title]) => ({ id, type, title, state: S.az.st[id] || 'Active', url: `${AZ_ORG}/Shop/_workitems/edit/${id}` }));
const azHead = w => `${w.type} ${w.id} - ${w.title}\n${w.url}`;
const azLinked = text => S.az.on ? azItems().filter(w => String(text).includes('/_workitems/edit/' + w.id)) : [];
const azStrip = (text, w) => String(text).split('\n').filter((l, i, a) => !l.includes(w.url) && !(a[i + 1] || '').includes(w.url)).join('\n').replace(/^\n+/, '');
const azWith = (text, list) => { const body = list.reduce(azStrip, String(text || '')); return list.length ? list.map(azHead).join('\n') + '\n\n' + body : body; };   // intestazioni in cima, come WorkItemText
function azCommitted(list) {   // dopo il commit: link alla revisione e, se scelto, nuovo stato
  if (!list.length || !(S.az.linkRev || S.az.comment || S.az.target)) return '';
  if (S.az.target) S.az.st[list[0].id] = S.az.target;
  S.az.target = '';
  return ' ' + L('Azure DevOps aggiornato: ', 'Azure DevOps updated: ') + list.map(w => '#' + w.id).join(', ') + '.';
}
async function azCheck(a) {
  const z = S.az.wiz; if (!z || z.busy) return;
  Object.assign(z, { org: a.org, project: a.project, auth: a.auth, busy: true, canEnable: false });
  const rows = [['org', L('Organizzazione e accesso', 'Organization and sign-in'), AZ_ORG], ['project', L('Progetto', 'Project'), 'Shop'], ['read', L('Lettura work item', 'Read work items'), L('2 work item aperti assegnati a te', '2 open work items assigned to you')], ['write', L('Scrittura work item', 'Write work items'), L('verificata su #482, senza modificarlo', 'checked on #482, without changing it')]];
  z.checks = rows.map(([id, label]) => ({ id, label, ok: null, detail: '' })); render();
  for (const [i, r] of rows.entries()) { await sleep(450); if (S.az.wiz !== z) return; Object.assign(z.checks[i], { ok: true, detail: r[2] }); render(); }
  z.busy = false; z.canEnable = true; S.az.on = true; render();   // come l'estensione: controlli a posto = attiva
}

function svnUpdate() {
  const out = []; const r = S.headRev + 1;
  const iv = fileBy('Core\\Services\\InventoryService.cs');
  const cart = fileBy('Web\\Controllers\\CartController.cs');
  const order = fileBy('Core\\Models\\Order.cs');
  const ck = fileBy('Web\\Controllers\\CheckoutController.cs');
  const k = S.scn;
  if (k === 'guide') {   // le tre revisioni dell'anteprima
    for (const e of guideIncoming()) {
      const diffs = [];
      for (const [p, text] of e.files) {
        let f = fileBy(p); out.push((f ? 'U    ' : 'A    ') + fwd(p)); diffs.push(mkDiff(p, f ? f.base : null, text, e.rev - 1, e.rev));
        if (!f) S.files.push(F(p, 'N', text, text)); else { if (f.st === 'N') f.text = text; f.base = text; }
      }
      S.log.unshift({ rev: e.rev, author: e.author, date: e.date, msg: e.msg, paths: e.paths, diff: diffs.join('\n') });
    }
    S.env.colleague = false; S.scn = 2;
  } else if (k === 0) {
    const nt = iv.base.replace('public int Available(string sku) => _repo.GetQty(sku);', 'public int Available(string sku) => Math.Max(0, _repo.GetQty(sku));');
    const diff = mkDiff(iv.path, iv.base, nt, r - 1, r);
    iv.base = nt; if (iv.st === 'N') iv.text = nt;
    S.log.unshift(inc(r, 'mrossi', 'InventoryService: la giacenza non puo\' essere negativa', [{ a: 'M', p: '/' + S.branch + '/Core/Services/InventoryService.cs' }], diff));
    out.push('U    Core/Services/InventoryService.cs'); S.headRev = r;
  } else if (k === 1) {
    const nt = cart.base.replace('return View(order);', 'return View(order ?? new Order());');
    const diff = mkDiff(cart.path, cart.base, nt, r - 1, r);
    const oldBase = cart.base; cart.base = nt;
    S.log.unshift(inc(r, 'lbianchi', 'Carrello: gestisce ordine nullo', [{ a: 'M', p: '/' + S.branch + '/Web/Controllers/CartController.cs' }], diff));
    S.headRev = r;
    if (cart.st === 'M') {
      cart.merged = cart.text.replace('return View(order);', 'return View(order ?? new Order());');
      cart.text = cart.text.replace('            return View(order);', '<<<<<<< .mine\n            return View(order);\n=======\n            return View(order ?? new Order());\n>>>>>>> .r' + r);
      cart.st = 'C'; cart.cfl = { kind: 'update', old: r - 1, neu: r }; out.push('C    Web/Controllers/CartController.cs');
    } else { cart.text = nt; out.push('U    Web/Controllers/CartController.cs'); }
    void oldBase;
  } else if (k === 2) {
    const nt = T.orderModel.replace('public int Id { get; set; }', 'public int Id { get; set; }\n        public string CustomerEmail { get; set; }');
    const diff = mkDiff(order.path, order.base, nt, r - 1, r);
    order.base = nt; order.text = nt;
    const cu = F('Core\\Models\\Customer.cs', 'N', 'namespace Acme.Shop.Core.Models\n{\n    public class Customer { public string Email { get; set; } }\n}', 'namespace Acme.Shop.Core.Models\n{\n    public class Customer { public string Email { get; set; } }\n}');
    S.files.push(cu);
    S.log.unshift(inc(r, 'gverdi', 'Aggiunge Customer e CustomerEmail sull\'ordine', [{ a: 'A', p: '/' + S.branch + '/Core/Models/Customer.cs' }, { a: 'M', p: '/' + S.branch + '/Core/Models/Order.cs' }], diff + '\n' + mkDiff(cu.path, null, cu.text, r)));
    out.push('A    Core/Models/Customer.cs', 'U    Core/Models/Order.cs'); S.headRev = r;
  } else {
    void ck;
    S.headRev = r;
    S.log.unshift(inc(r, 'mrossi', 'Aggiorna README e commenti', [{ a: 'M', p: '/' + S.branch + '/Acme.Shop.sln' }], mkDiff('Acme.Shop.sln', T.sln, T.sln + '\n# VisualStudioVersion = 17', r - 1, r)));
    out.push('U    Acme.Shop.sln');
  }
  S.scn++; S.wcRev = S.headRev;
  out.push(`Updated to revision ${S.headRev}.`);
  out.forEach(l => logCmd(l));
  return out;
}
﻿
// ---------- modali (stile message box di VS) ----------
const overlay = () => $('#overlay');
const mstack = [];
const TR = s => __mockBridge.tr(s);
function modal(o) {
  return new Promise(resolve => {
    const el = document.createElement('div');
    el.className = 'modal' + (o.wide ? ' wide' : '');
    el.setAttribute('role', 'dialog'); el.setAttribute('aria-modal', 'true');
    const btns = (o.buttons || [{ label: 'OK', value: true, primary: true }]);
    el.innerHTML = `${o.banner ? `<div class="banner">${o.banner}</div>` : ''}
      <div class="m-title"><span>${esc(TR(o.title || 'SVNAssist'))}</span><button class="btn ghost sm" data-m="x" aria-label="${L('Chiudi', 'Close')}">&#10005;</button></div>
      <div class="m-body ${o.icon ? 'msg' : ''}">${o.icon ? `<div class="m-ico">${o.icon}</div>` : ''}<div style="flex:1;min-width:0">${o.body || ''}</div></div>
      <div class="m-foot">${o.footLeft ? `<span class="l">${o.footLeft}</span>` : ''}${btns.map((b, i) => `<button class="btn ${b.primary ? 'primary' : ''}" data-m="${i}" ${b.disabled ? 'disabled' : ''}>${esc(TR(b.label))}</button>`).join('')}</div>`;
    const entry = { el, close: null };
    const close = v => {
      const i = mstack.indexOf(entry); if (i >= 0) mstack.splice(i, 1);
      el.remove(); syncModals(); resolve(v);
    };
    entry.close = close;
    entry.cancel = () => close(o.cancel !== undefined ? o.cancel : (btns.length === 1 ? btns[0].value : false));
    el.addEventListener('click', e => {
      const b = e.target.closest('[data-m]'); if (!b) return;
      if (b.dataset.m === 'x') return entry.cancel();
      const btn = btns[+b.dataset.m];
      if (btn.onClick) { const r = btn.onClick(el, close); if (r === false) return; }
      close(btn.value);
    });
    overlay().appendChild(el); mstack.push(entry); syncModals();
    if (o.onOpen) o.onOpen(el, close);
    const f = el.querySelector('.btn.primary') || el.querySelector('input,textarea,select,button[data-m]');
    if (f) f.focus();
  });
}
function syncModals() {
  const ov = overlay();
  ov.classList.toggle('on', mstack.length > 0);
  mstack.forEach((m, i) => m.el.style.display = i === mstack.length - 1 ? '' : 'none');
}
const prompt = (text, kind = 'ok', title) => modal({
  title: title || 'SVNAssist', icon: kind === 'okcancel' ? '&#10067;' : '&#8505;&#65039;', body: `<p>${esc(TR(text))}</p>`,
  buttons: kind === 'okcancel' ? [{ label: 'OK', value: true, primary: true }, { label: 'Annulla', value: false }] : [{ label: 'OK', value: true, primary: true }],
  cancel: kind === 'okcancel' ? false : true,
});
function toast(msg, ms = 3200) {
  const t = document.createElement('div'); t.className = 'toast'; t.textContent = TR(msg); $('#toasts').appendChild(t);
  setTimeout(() => t.remove(), ms);
}

// ---------- prima verifica svn.exe (SvnSetupAssistant) ----------
async function ensureSvn() {
  if (S.env.svn) return true;
  if (S.sess.svnPrompted) return false;
  S.sess.svnPrompted = true;
  const ok = await prompt('SVNAssist non ha trovato il client a riga di comando di Subversion (svn.exe) sul sistema.\n\nÈ necessario per tutte le operazioni SVN. Vuoi installarlo ora?', 'okcancel');
  S.f.svnPromptDone = true; S.f.svnPromptChoice = ok ? 'ok' : 'cancel';
  if (!ok) { render(); return false; }
  if (S.env.winget) {
    const lines = ['> winget install --id Slik.Subversion -e --accept-package-agreements --accept-source-agreements', 'Trovato Subversion [Slik.Subversion] Versione 1.14.2', 'Download in corso: https://sliksvn.com/pub/Slik-Subversion-1.14.2-x64.msi', '  ██████████████████████████████  5.8 MB / 5.8 MB', 'Hash del programma di installazione verificato', 'Avvio dell\'installazione del pacchetto...', 'Installazione completata'];
    let box;
    const done = modal({ title: 'winget', wide: false, body: '<pre id="wg" style="margin:0;background:#0c0c0c;border:1px solid var(--bd);padding:8px;min-height:150px;font:11.5px/1.5 var(--mono);white-space:pre-wrap"></pre>', buttons: [{ label: 'Chiudi', value: true, primary: true, disabled: true }], onOpen: el => { box = el; } });
    await sleep(100);
    const pre = box.querySelector('#wg');
    for (const l of lines) { pre.textContent += l + '\n'; await sleep(650); }
    S.pending.svn = true; logCmd('[winget] installazione di svn.exe terminata (da ricontrollare)');
    box.querySelector('[data-m="0"]').disabled = false; box.querySelector('[data-m="0"]').focus();
    await done;
  } else {
    toast('winget non disponibile: apertura di https://sliksvn.com/download/ nel browser', 4500);
  }
  await prompt('Una volta completata l\'installazione di SVN, riavvia Visual Studio (o riapri il pannello SVN) per usare SVNAssist.');
  render();
  return false;
}

// ---------- catena provider AI (AiServiceFactory) ----------
const isGhModels = e => { try { const u = new URL(e); return u.protocol === 'https:' && u.hostname.toLowerCase() === 'models.github.ai'; } catch (e2) { return false; } };
function resolveChain() {
  const st = S.settings, p = (st.aiprovider || '').trim().toLowerCase();
  const use = n => p === n || p === 'auto' || p === '';
  const all = [], c = [];
  // Copilot
  if (p === 'copilot' || (use('copilot') && S.env.copilotRuntime)) {
    if (S.env.gh || p === 'copilot') { c.push({ k: 'copilot', name: 'GitHub Copilot' }); all.push({ k: 'copilot', name: 'GitHub Copilot', ok: true }); }
  } else if (use('copilot')) all.push({ k: 'copilot', name: 'GitHub Copilot', ok: false, why: 'runtime non scaricato (in auto non parte il download)' });
  if (use('claudecode')) { if (S.env.claudeInstalled) { c.push({ k: 'claudecode', name: 'Claude Code' }); all.push({ k: 'claudecode', name: 'Claude Code', ok: true }); } else all.push({ k: 'claudecode', name: 'Claude Code', ok: false, why: 'claude.exe non trovato' }); }
  if (use('claude')) { if (st.anthropicapikey.trim() || S.env.anthropicKey) { c.push({ k: 'claude', name: 'Claude API' }); all.push({ k: 'claude', name: 'Claude API', ok: true }); } else all.push({ k: 'claude', name: 'Claude API', ok: false, why: 'nessuna API key' }); }
  if (use('openai')) {
    let key = st.aiapikey.trim(), viaGh = false;
    if (!key && isGhModels(st.aiendpoint) && S.env.gh) { key = 'gh'; viaGh = true; }
    if (key) { c.push({ k: 'openai', name: 'OpenAI-compatibile', viaGh }); all.push({ k: 'openai', name: 'OpenAI-compatibile', ok: true }); }
    else all.push({ k: 'openai', name: 'OpenAI-compatibile', ok: false, why: 'nessuna key' + (!isGhModels(st.aiendpoint) ? ' (token GitHub NON inviato a un endpoint non GitHub)' : '') });
  }
  return { chain: c, all, auto: p === 'auto' || p === '' };
}
async function downloadCopilot(setDl) {
  setDl({ pct: 0, label: 'Download di SHA256SUMS.txt dalla release GitHub...' }); await sleep(600);
  for (let i = 0; i <= 25; i++) { const pct = i * 4; setDl({ pct, label: `Download github-copilot-<versione>-win32-x64.tgz: ${pct} / 100 MB` }); await sleep(110); }
  setDl({ pct: 100, label: 'Verifica SHA-256 del file scaricato...' }); await sleep(900);
  setDl({ pct: 100, label: 'Hash corretto. Estrazione in %LOCALAPPDATA%\\SVNAssist\\copilot-runtime...' }); await sleep(900);
  setDl({ pct: 100, label: 'Pulizia parti inutilizzate (~250 MB su disco)...' }); await sleep(500);
  S.env.copilotRuntime = true; logCmd('[copilot] runtime installato');
  setDl(null);
}

// ---------- generazione messaggi (simulata, derivata dalle modifiche vere) ----------
function langOf(l) { l = (l || 'auto').toLowerCase(); return l === 'english' || (l === 'auto' && __mockBridge.getLang() === 'en') ? 'en' : 'it'; }
const VERB = { it: { A: 'Aggiunge', M: 'Aggiorna', D: 'Rimuove', R: 'Riscrive', C: 'Risolve il conflitto in' }, en: { A: 'Add', M: 'Update', D: 'Remove', R: 'Rewrite', C: 'Resolve conflict in' } };
function changedForAi() {
  const sel = new Set(S.vm.files.filter(x => x.sel).map(x => x.path));   // nessun file scelto = tutte le modifiche, come Commit All
  const fs = S.files.filter(f => ['A', 'M', 'D', 'R', 'C'].includes(f.st) && !f.dir && (!sel.size || sel.has(f.path)));
  const pr = { A: 0, R: 1, M: 2, C: 3, D: 4 };
  return fs.sort((a, b) => pr[a.st] - pr[b.st]);
}
function descOf(f, l) { return (l === 'en' ? f.en : f.it) || base(f.path); }
function genMessage(lang) {
  const l = langOf(lang), fs = changedForAi();
  if (!fs.length) return l === 'en' ? 'Update configuration' : 'Aggiorna la configurazione';
  const v = VERB[l], and = l === 'en' ? ' and ' : ' e ';
  const cl = f => `${v[f.st]} ${descOf(f, l)}`;
  let title = cl(fs[0]);
  if (fs[1]) { const t2 = title + and + cl(fs[1]).replace(/^(\S+)/, m => m.toLowerCase()); if (t2.length <= 72) title = t2; }
  const body = fs.slice(0, 6).map(f => `- ${v[f.st]} ${base(f.path)}: ${descOf(f, l)}`).join('\n');
  return title + '\n\n' + body;
}
function improveMessage(draft, lang, style) {
  const l = langOf(lang); let ls = draft.trim().split('\n');
  let t = ls[0].trim().replace(/[.\s]+$/, '');
  const map = l === 'en' ? [[/^fix(ed)?\b/i, 'Fix'], [/^add(ed)?\b/i, 'Add'], [/^updat(ed|e)\b/i, 'Update']] : [[/^fix(ed)?\b/i, 'Corregge'], [/^(added|aggiunto|aggiunta)\b/i, 'Aggiunge'], [/^(updated|aggiornato|aggiornata)\b/i, 'Aggiorna']];
  for (const [re, r] of map) if (re.test(t)) { t = t.replace(re, r); break; }
  t = t.charAt(0).toUpperCase() + t.slice(1);
  let extra = '';
  if (t.length > 72) { const cut = t.lastIndexOf(' ', 69); extra = t.slice(cut + 1); t = t.slice(0, cut) + '...'; }
  let body = ls.slice(1).map(x => x.trim()).filter(Boolean).map(x => x.startsWith('-') ? x : '- ' + x);
  if (extra) body.unshift('- ...' + extra);
  if (!body.length) { const v = VERB[l]; body = changedForAi().slice(0, 4).map(f => `- ${v[f.st]} ${base(f.path)}`); }
  if (style === 'shorter') return t;   // solo il titolo
  if (style === 'detailed') body = body.concat(changedForAi().slice(0, 6).map(f => `- ${VERB[l][f.st]} ${base(f.path)}`).filter(x => !body.includes(x)));
  return t + (body.length ? '\n\n' + body.join('\n') : '');
}

// ---------- esecuzione AI condivisa (tool window + dialog) ----------
async function aiCore(kind, ui, style) {
  const r = resolveChain();
  if (!r.chain.length) {
    ui.trace([]); S.f.aiNone = true; S.f.aiPromptShown = true;
    ui.status('Nessun provider AI configurato: completa la procedura guidata.'); wizOpen(true); return;
  }
  if (kind === 'improve' && !ui.draft().trim()) { ui.status(ui.noDraft); return; }
  if (!S.vm.wcPath) { ui.status('Nessuna working copy configurata.'); return; }
  const selAll = commitSet().files;   // come il commit: Staged, o (vuoto) tutte le modifiche dei file versionati
  if (!selAll.length) { ui.status('Nessuna modifica da committare.'); return; }
  const selPaths = selAll.filter(f => !f.dir && ['M', 'A', 'D', 'R', 'C'].includes(f.st)).map(f => f.path);
  ui.busy(true);
  const trace = r.auto ? r.all.map(a => ({ name: a.name, k: a.k, state: a.ok ? 'wait' : 'skip', detail: a.ok ? '' : a.why })) : r.chain.map(a => ({ name: a.name, k: a.k, state: 'wait', detail: '' }));
  ui.trace(trace);
  try {
    ui.status(kind === 'improve' ? ui.improving : ui.generating);
    let diff;
    await svn('diff -x "-U 0 -p" --no-diff-deleted ' + selPaths.map(p => '"' + fwd(p) + '"').join(' '), 500); diff = selPaths.map(p => fileDiffText(p, 0)).filter(Boolean).join('\n').trim();
    if (!diff.trim() && !S.env.bigDiff && kind !== 'improve') { ui.status(ui.noDiff); ui.trace([]); return; }
    const size = S.env.bigDiff ? 54000 : diff.length;
    if (size > 28000 - 1000) {
      const n = Math.ceil(size / 12000);
      for (let i = 1; i <= n; i++) { ui.status(`Diff grande (${Math.round(size / 1000)} KB): riassunto blocco ${i}/${n}...`); await sleep(450); }
    }
    const errors = []; let result = null, first = true, usedName = '';
    for (const c of r.chain) {
      const t = trace.find(x => x.k === c.k); t.state = 'run'; ui.trace(trace);
      try {
        if (S.env.failFirst && first) { await sleep(800); throw new Error(c.k === 'claude' ? 'Anthropic API 529: overloaded_error' : 'AI API error 429 TooManyRequests: rate limit exceeded'); }
        if (c.k === 'copilot') {
          if (!S.env.copilotRuntime) await downloadCopilot(d => ui.dl(d));
          if (!S.env.gh) throw new Error("Sessione Copilot non autenticata: esegui 'gh auth login'");
        } else if (c.k === 'claudecode') {
          await sleep(500);
          if (!S.env.claudeLogin) throw new Error('Claude Code fallito (exit code 1): Not logged in - Please run /login');
        }
        await sleep(1000);
        result = kind === 'improve' ? improveMessage(ui.draft(), ui.lang(), style) : genMessage(ui.lang());
        t.state = 'ok'; usedName = c.name; ui.trace(trace); break;
      } catch (e) { t.state = 'fail'; t.detail = e.message; errors.push(`${c.name === 'Copilot' ? 'GitHub Copilot' : c.name}: ${e.message}`); ui.trace(trace); }
      first = false;
    }
    if (result == null) throw new Error(r.chain.length > 1 ? 'Nessun provider AI ha risposto.\n' + errors.join('\n') : errors[0].replace(/^[^:]+: /, ''));
    ui.set(result);
    ui.status((kind === 'improve' ? 'Messaggio migliorato' : 'Messaggio generato con AI') + ` (${usedName}).`);
  } catch (e) { ui.status(ui.err + e.message); }
  finally { ui.busy(false); render(); ui.after && ui.after(); }
}
const vmAiUi = () => ({
  wizard: true, noProv: 'Nessun provider AI disponibile (Copilot, Claude o token GitHub).', noDraft: 'Scrivi prima una bozza del messaggio da migliorare.', noDiff: 'Nessun diff disponibile.',
  generating: 'Generazione in corso...', improving: 'Miglioramento in corso...', generated: 'Messaggio generato con AI.', improved: 'Messaggio migliorato.', err: 'Errore AI: ',
  status: t => { S.vm.aiMsg = t; S.vm.aiSeq = (S.vm.aiSeq || 0) + 1; render(); }, busy: b => { S.vm.aiBusy = b; render(); }, draft: () => S.vm.commitMsg, set: t => { S.vm.commitMsg = azWith(t, azLinked(S.vm.commitMsg)); S.vm.textSeq = (S.vm.textSeq || 0) + 1; },
  lang: () => S.vm.lang || S.settings.defaultlanguage, trace: t => { S.vm.trace = t.map(x => ({ ...x })); render(); }, dl: d => { S.vm.dl = d; render(); },
});

// ---------- view model: SVN Changes (specchio di SvnStatusToolWindowData) ----------
const DEFAULT_SEL = [];   // come Git: nulla e' in Staged da solo, lo mette l'utente (Staged vuoto = "Commit All")
const LOCKS = new Set();   // file bloccati (svn lock) nella demo
function mkItem(e, old) {
  const st = e.st;
  return { path: e.path, st, action: STNAME[st] || 'Sconosciuto', sel: old && old.has(e.path) ? old.get(e.path) : DEFAULT_SEL.includes(st), dir: e.dir, prop: e.prop,
    canAdd: st === '?', canIgn: st === '?', canDel: st !== '?', canRev: ['M', 'A', 'D', 'C', '!', 'R'].includes(st), canRes: st === 'C', canDiff: st !== '?' || !e.dir, locked: LOCKS.has(e.path) };
}
function setStatus(m) { S.vm.statusAuto = false; S.vm.statusMsg = m; S.vm.err = false; S.vm.statusSeq = (S.vm.statusSeq || 0) + 1; }
function vmSummary() {
  const f = S.vm.files; if (!f.length) return 'Nessuna modifica.';
  const c = f.filter(x => x.st === 'C').length, m = f.filter(x => x.st !== 'C' && x.st !== '?').length, u = f.filter(x => x.st === '?').length, p = [];
  if (c) p.push(`${c} in conflitto`); if (m) p.push(`${m} modificati`); if (u) p.push(`${u} non versionati`);
  return p.join(', ') + '.';
}
async function vmRefresh(statusMsg, reloadBranch) {
  const vm = S.vm;
  if (!vm.wcPath.trim() && S.settings.workingcopypath.trim()) vm.wcPath = S.settings.workingcopypath.trim();
  if (!vm.wcPath.trim()) { vm.showInput = true; vm.statusMsg = 'Inserisci il percorso della working copy.'; render(); return; }
  vm.showInput = false; vm.loading = true; render();
  try {
    if (reloadBranch || !vm.branch) await svn('info --show-item relative-url', 200);
    await svn('status --xml', 350);
    if (vm.wcPath.trim().replace(/\\$/, '').toLowerCase() !== WC.toLowerCase()) throw new Error(`svn: E155007: '${vm.wcPath}' is not a working copy`);
    vm.branch = S.branch;
    const old = new Map(vm.files.map(f => [f.path, f.sel]));
    vm.files = statusList().map(e => mkItem(e, old));
    if (statusMsg != null) setStatus(statusMsg); else if (vm.statusAuto) vm.statusMsg = vmSummary();
    S.f.wcLoaded = true;
  } catch (e) { vm.statusMsg = 'Errore: ' + e.message; vm.showInput = true; }
  vm.loading = false; render();
}
async function autoDetect() {
  const vm = S.vm, sol = S.solution, root = sol && sol.inWc ? WC : null;
  if (!root) {
    if (vm.autoDetected) { vm.autoDetected = false; vm.wcPath = ''; vm.branch = ''; vm.files = []; vm.showInput = true; vm.diffVisible = false; vm.diffTitle = ''; vm.diffContent = ''; }
    if (!vm.wcPath.trim()) { vm.showInput = true; vm.statusMsg = sol ? 'La solution corrente non è una working copy SVN.' : 'Inserisci il percorso della working copy e premi Refresh.'; }
    render(); return;
  }
  if (vm.wcPath.toLowerCase() === root.toLowerCase()) return;
  vm.autoDetected = true; vm.wcPath = root; vm.showInput = false; vm.statusAuto = true; vm.statusMsg = 'Working copy SVN rilevata automaticamente, aggiornamento...'; render();
  await sleep(600); await vmRefresh(undefined, true);
}
async function openStatus() {
  S.ui.statusOpen = true; S.ui.view = 'dock'; S.ui.seOpen = false; S.ui.menu = null; render();
  await ensureSvn();
  prqInit();
  await autoDetect();
  if (S.vm.wcPath && S.vm.err === false && !S.vm.files.length && !S.f.wcLoaded) await vmRefresh(undefined, true);
}
// Come Git: i file in Staged; se Staged e' vuoto tutte le modifiche dei file versionati (mai i non versionati).
function commitSet() {
  const staged = S.vm.files.filter(f => f.sel);
  if (staged.length) return { files: staged, all: false };
  const v = S.vm.files.filter(f => ['M', 'A', 'D', 'R', '!', 'C'].includes(f.st));
  return { files: v, all: v.length > 0 };
}
async function vmCommit(ask = true, addNew = false) {
  const vm = S.vm, cs = commitSet(), un = S.files.filter(f => f.st === '?');
  // Commit All con file non versionati: prima la domanda (Si' / No / Annulla), come nell'estensione.
  if (ask && cs.all && vm.commitMsg.trim() && un.length) { vm.cwarn = { count: un.length, items: un.slice(0, 10).map(f => fwd(f.path)), more: Math.max(0, un.length - 10) }; return render(); }
  const sel = addNew && cs.all ? cs.files.concat(un) : cs.files;
  if (!sel.length) { setStatus('Nessuna modifica da committare.'); return render(); }
  if (!vm.commitMsg.trim()) { setStatus('Scrivi un messaggio di commit.'); return render(); }
  const conf = sel.filter(f => f.st === 'C');
  if (conf.length) { setStatus(`Risolvi prima i conflitti (${conf.length} file): svn non committa file in conflitto.`); return render(); }
  try {
    setStatus('Commit in corso...'); render();
    const chosen = new Set(sel.map(f => f.path)), parents = [];
    sel.forEach(e => { let p = parentDir(e.path); while (p && p !== '.') { const pe = vm.files.find(x => x.path === p); if (pe && !chosen.has(p) && ['A', '?', 'R'].includes(pe.st) && !parents.includes(pe)) parents.push(pe); p = parentDir(p); } });
    const entries = parents.concat(sel);
    const toAdd = entries.filter(e => e.st === '?');
    const whole = toAdd.filter(e => e.dir).flatMap(e => wcUnder(e.path).filter(f => f.st === '?' && f.path !== e.path).map(f => f.path));
    if (toAdd.length) { await svn(`add --force --targets (${toAdd.length} elementi)`, 350); toAdd.forEach(e => svnAdd(e.path)); whole.forEach(p => { if (fileBy(p) && fileBy(p).st === '?') svnAdd(p); }); }
    const toDel = entries.filter(e => e.st === '!');
    if (toDel.length) { await svn(`delete --targets (${toDel.length} elementi)`, 350); toDel.forEach(e => svnDelete(e.path)); }
    const paths = [...new Set(entries.map(e => e.path).concat(whole))];
    const first = vm.commitMsg.trim().split('\n')[0];
    await svn(`commit --depth empty -m "${first}" --targets (${paths.length} elementi)`, 900);
    const rev = svnCommit(paths, vm.commitMsg.trim()), azDone = azCommitted(azLinked(vm.commitMsg));
    S.mixed = true;   // come svn: i file committati sono a una revisione piu' recente della radice (revisioni miste)
    S.recentMsgs = [vm.commitMsg.trim()].concat(S.recentMsgs.filter(x => x !== vm.commitMsg.trim())).slice(0, 25);   // tendina "Recenti": al massimo 25, senza doppioni
    vm.commitMsg = ''; vm.textSeq = (vm.textSeq || 0) + 1; vm.aiMsg = ''; vm.trace = [];
    toast(`Creata la revisione r${rev} (visibile in Log / History)`);
    await vmRefresh(TR(`Commit completato: revisione ${rev} (${sel.length} elementi).`) + azDone, true);
  } catch (e) { await vmRefresh(`Errore commit: ${e.message}`); }
}
function updMsg() { const n = S.files.filter(f => f.st === 'C').length; return `Aggiornato alla revisione ${S.headRev}` + (n ? `: ${n} file in conflitto.` : '.'); }
async function vmUpdate() {
  const vm = S.vm;
  if (!vm.wcPath.trim()) { setStatus('Nessuna working copy configurata.'); return render(); }
  try {
    setStatus('Update in corso...'); render();
    await svn('update', 900);
    S.mixed = false;   // dopo l'update la working copy e' tutta alla stessa revisione
    const out = svnUpdate();
    await progRun('update', 'SVN Update', 'Update in corso...', ["Updating '.':", ...out, `Updated to revision ${S.headRev}.`]);
    await vmRefresh(updMsg(), true);
    progDone(true, updMsg(), out.filter(l => /^C /.test(l)).length);
    await offerResolve(out.filter(l => /^C /.test(l)).length);
  } catch (e) { if (e.cancelled) return render(); setStatus('Errore update: ' + e.message); progDone(false, 'Errore update: ' + e.message); render(); }
}

// Update to revision: scelta guidata (modale con le ultime revisioni, HEAD, numero) come nel prodotto.
async function vmUpdateRev() {
  if (!S.vm.wcPath.trim()) { setStatus('Nessuna working copy configurata.'); return render(); }
  S.vm.rp = { limit: 30, loading: true, error: '' }; render();
  await svn('log --xml -l 30', 500); if (S.vm.rp) S.vm.rp.loading = false; render();
}
async function rpMore() {
  const r = S.vm.rp; if (!r || r.loading) return;
  r.limit += 30; r.loading = true; render(); await svn(`log --xml -l ${r.limit}`, 500); r.loading = false; render();
}
async function rpOk(a) {
  const r = S.vm.rp; if (!r) return;
  const typed = String(a.rev || '').trim(), rev = /^head$/i.test(typed) ? 'HEAD' : /^\d{1,18}$/.test(typed) && +typed > 0 ? String(+typed) : null;
  if (!rev) { r.error = `"${typed}" non è una revisione valida: scrivi un numero intero positivo (es. 1234) oppure HEAD.`; return render(); }
  S.vm.rp = null;
  try {
    setStatus(`Update alla revisione ${rev} in corso...`); render();
    await svn(`update -r ${rev}`, 900);
    S.wcRev = rev === 'HEAD' ? S.headRev : Math.min(+rev, S.headRev);
    await vmRefresh(`Aggiornato alla revisione ${S.wcRev}.`, true);
  } catch (e) { setStatus('Errore update: ' + e.message); render(); }
}
// SVN Switch: elenco finto di trunk/branch/tag (come il backend: l'elemento corrente e' marcato, si passa solo a voci dell'elenco).
// [nome, tipo, ultima revisione, autore, giorni fa]: come svn list --xml sulle cartelle del layout. 220+ branch finti per provare ricerca, filtri e scorrimento.
const SW_ITEMS = (() => {
  let seed = 7; const rnd = n => (seed = (seed * 48271) % 2147483647) % n;
  const people = ['mrossi', 'lbianchi', 'gverdi', 'sneri', 'fconti'], topics = ['checkout', 'coupon', 'carrello', 'spedizioni', 'fatture', 'report', 'login', 'catalogo', 'resi', 'newsletter', 'ricerca', 'pagamenti', 'magazzino', 'api', 'ui'], kinds = ['feature', 'bugfix', 'hotfix', 'spike'];
  const br = [['branches/feature-coupon', 'branch', 131, 'gverdi', 2], ['branches/feature-payments', 'branch', 116, 'mrossi', 17], ['branches/release-2.1', 'branch', 123, 'mrossi', 8]], seen = new Set(br.map(b => b[0]));
  while (br.length < 224) { const n = `branches/${kinds[rnd(kinds.length)]}-${topics[rnd(topics.length)]}-${1 + rnd(99)}`; if (!seen.has(n)) { seen.add(n); br.push([n, 'branch', 20 + rnd(104), people[rnd(people.length)], 1 + rnd(400)]); } }
  const tags = []; for (let v = 1; v <= 3; v++) for (let m = 0; m < 8; m++) tags.push([`tags/v${v}.${m}`, 'tag', 10 + v * 8 + m, 'mrossi', 40 + v * 60 + m * 5]);
  const byName = (a, b) => a[0].localeCompare(b[0], 'en', { numeric: true });
  return [['trunk', 'trunk', 124, 'lbianchi', 1], ...br.sort(byName), ...tags.sort(byName)];
})();
// SVN Update / Merge / Switch che lasciano conflitti: nessun dialogo, si porta solo in primo piano Changes (sezione Conflitti).
async function offerResolve(n) {
  if (n <= 0) return;
  S.ui.statusOpen = true; S.ui.view = 'dock'; S.ui.seOpen = false; S.ui.menu = null;
  setStatus(`${n} file in conflitto: risolvili nella sezione Conflitti, poi committa.`); render();
}
// Sezione Conflitti: edit = editor di merge a 3 vie (nella demo un risultato di esempio), mine/theirs con conferma, resolved = resolve --accept working
const cflAux = f => { const c = f.cfl || { kind: 'update', old: S.headRev - 1, neu: S.headRev }; return c.kind === 'merge' ? [f.path + '.working', f.path + '.merge-left.r' + c.old, f.path + '.merge-right.r' + c.neu] : [f.path + '.mine', f.path + '.r' + c.old, f.path + '.r' + c.neu]; };
// Editor di merge a 3 riquadri come quello di Visual Studio: scheda nell'area dei documenti, sopra le due versioni, sotto il risultato modificabile.
const MRG = '__merge';
function mrgParts(text) {   // righe comuni (stringhe) e blocchi in conflitto ({mine, theirs})
  const out = []; let c = null, side = '';
  for (const l of text.split('\n')) {
    if (l.startsWith('<<<<<<<')) { c = { mine: [], theirs: [] }; side = 'mine'; out.push(c); }
    else if (c && l.startsWith('=======')) side = 'theirs';
    else if (c && l.startsWith('>>>>>>>')) c = null;
    else if (c) c[side].push(l);
    else out.push(l);
  }
  return out;
}
const mrgText = m => m.parts.flatMap(x => typeof x === 'string' ? [x] : x.useTheirs || x.useMine ? [...(x.useTheirs ? x.theirs : []), ...(x.useMine ? x.mine : [])] : ['']).join('\n');
const mrgLeft = m => m.typed ? 0 : m.parts.filter(x => x.mine && !x.useMine && !x.useTheirs).length;
function mrgOpen(f) {
  if (!S.ui.merge || S.ui.merge.path !== f.path) { const m = S.ui.merge = { path: f.path, parts: mrgParts(f.text), typed: false, back: S.ui.active, n: Date.now() }; m.text = mrgText(m); }
  S.ui.active = MRG; S.ui.view = 'doc'; S.ui.seOpen = false;
  setStatus('Editor di merge aperto (vsDiffMerge): salva il risultato, poi premi "Segna come risolto".');
}
function mrgClose(accept) {
  const m = S.ui.merge, f = m && fileBy(m.path); if (!m) return;
  if (accept && f) { f.text = m.text; S.ui.buf[f.path] = undefined; }
  S.ui.merge = null; if (S.ui.active === MRG) S.ui.active = m.back; S.ui.view = 'dock';
  setStatus(accept ? L('Risultato del merge salvato: ora premi "Segna come risolto".', 'Merge result saved: now press "Mark as resolved".') : 'Editor di merge chiuso senza salvare: il file ha ancora i marcatori di conflitto.');
  render();
}
function mrgState() {   // si aggiorna senza ridisegnare: non si perde il cursore mentre si scrive
  const n = mrgLeft(S.ui.merge); $('#mrgOk').disabled = n > 0;
  $('#mrgN').textContent = n ? L('Conflitti da risolvere: ', 'Conflicts to resolve: ') + n : L('Nessun conflitto da risolvere', 'No conflicts left to resolve');
}
function renderMerge(text) {
  const m = S.ui.merge, key = [m.path, m.n, __mockBridge.getLang()].join('|');
  if ($('#mrg') && $('#mrg').dataset.k === key) return;
  const pane = (side, use, title) => {
    let n = 0;
    const row = (l, hl, box) => `<div class="ml${hl ? ' hl' : ''}"><i>${box || ''}</i><b>${++n}</b><span>${esc(l) || ' '}</span></div>`;
    const box = (x, i) => `<input type="checkbox" data-mrg="${i}|${use}" ${x[use] ? 'checked' : ''} aria-label="${L('Usa questa versione', 'Use this version')}">`;
    return `<section class="${side}"><h5>${title}</h5><div class="mp">${m.parts.map((x, i) => typeof x === 'string' ? row(x) : x[side].map((l, k) => row(l, true, k ? '' : box(x, i))).join('')).join('')}</div></section>`;
  };
  text.innerHTML = `<div id="mrg" data-k="${esc(key)}"><div class="mrg-bar"><button class="btn sm primary" id="mrgOk" data-act="mergeAccept">${L('Accetta merge', 'Accept Merge')}</button><span id="mrgN"></span></div>
    <div class="mrg-top">${pane('theirs', 'useTheirs', L('Server (il collega)', 'Server (your colleague)'))}${pane('mine', 'useMine', L('La tua versione', 'Your version'))}</div>
    <section class="res"><h5>${L('Risultato', 'Result')} · ${esc(base(m.path))}</h5><textarea id="mrgText" spellcheck="false" wrap="off" aria-label="${L('Risultato', 'Result')}">${esc(m.text)}</textarea></section></div>`;
  $$('#mrg .mp').forEach(p => { const h = p.querySelector('.hl'); if (!h) return; p.scrollTop = h.offsetTop - p.offsetTop - p.clientHeight / 2;
    const s = h.querySelector('span'), t = s.textContent; p.scrollLeft = s.offsetWidth * (t.length - t.trimStart().length) / t.length - 8; });   // salta il rientro: si vede subito la parte che cambia
  const ta = $('#mrgText'); ta.scrollTop = m.parts.findIndex(x => x.mine) * 19 - ta.clientHeight / 2;
  mrgState();
}
async function conflictOp(op, key) {
  const row = getRow(key), f = row && row.file && (fileBy(row.file.path) || row.file);   // il file vero, non la copia mostrata nell'elenco: qui il testo cambia
  if (!f || f.st !== 'C') { setStatus('Seleziona un file in conflitto da risolvere.'); return render(); }
  try {
    if (op === 'edit') {
      const [mine, left, right] = cflAux(f);
      await svn(`vsDiffMerge.exe "${fwd(right)}" "${fwd(mine)}" "${fwd(left)}" "${fwd(f.path)}" /m`, 500);
      mrgOpen(f);
      return render();
    }
    if (op === 'mine' || op === 'theirs') {
      const text = op === 'mine' ? `Tenere la TUA versione di "${f.path}"? Le modifiche arrivate dal server su questo file vengono scartate.` : `Prendere la versione LORO (del server) di "${f.path}"? Le TUE modifiche locali su questo file vengono scartate.`;
      if (!await confirmBox(text)) return;
    }
    if (op === 'bothMT' || op === 'bothTM') {
      if (f.tree || f.prop) { setStatus('"Usa entrambe" vale solo per i conflitti di testo.'); return render(); }
      if (!await confirmBox(`Tenere entrambe le versioni di "${f.path}", prima la ${op === 'bothMT' ? 'TUA poi la LORO' : 'LORO poi la TUA'}, per ogni blocco in conflitto? Il file viene riscritto senza marcatori; controllalo prima di committare.`)) return;
      f.text = f.merged || T.checkoutMerged; S.ui.buf[f.path] = undefined;   // nella demo il risultato e' quello di esempio
    }
    const mode = { mine: 'mine-full', theirs: 'theirs-full', resolved: 'working', bothMT: 'working', bothTM: 'working' }[op];
    setStatus('Risoluzione conflitto in corso...'); render();
    await svn(`resolve --accept ${mode} "${fwd(f.path)}"`, 400); svnResolve(f.path, mode);
    await vmRefresh(`Conflitto risolto: ${f.path}`);
  } catch (e) { setStatus(`Errore resolve: ${e.message}`); render(); }
}
// "Segna tutti come risolti" sui conflitti ad albero: conferma con l'elenco, poi resolve --accept working su ognuno (un errore su uno non ferma gli altri)
async function resolveTreeConflicts() {
  const trees = S.files.filter(f => f.st === 'C' && f.tree);
  if (!trees.length) { setStatus('Nessun conflitto ad albero da risolvere.'); return render(); }
  if (!await confirmBox(`Segnare come risolti ${trees.length} conflitti ad albero (rinomine/cancellazioni)? Sistema prima la struttura a mano: svn non controlla nulla.\n\n${trees.map(f => '• ' + fwd(f.path) + ' (Conflitto ad albero)').join('\n')}`)) return;
  setStatus('Risoluzione conflitti ad albero in corso...'); render();
  for (const f of trees) { await svn(`resolve --accept working "${fwd(f.path)}"`, 300); svnResolve(f.path, 'working'); }
  await vmRefresh(`Conflitti ad albero risolti: ${trees.length}.`);
}
// "Usa la mia / Usa la loro per tutti": solo i conflitti di testo (mai ad albero), con conferma che elenca i file
async function resolveAllConflicts(op, keys) {
  const sel = keys ? new Set(keys.map(k => { const r = getRow(k); return r && r.entries ? r.entries.map(e => e.path) : r && r.file ? [r.file.path] : []; }).flat()) : null;
  const texts = S.files.filter(f => f.st === 'C' && !f.tree && !f.prop && (!sel || sel.has(f.path)));
  if (!texts.length) { setStatus('Nessun conflitto di testo da risolvere.'); return render(); }
  const list = texts.map(f => '• ' + fwd(f.path) + ' (Conflitto)').join('\n');
  if (op === 'bothMT' || op === 'bothTM') {
    if (!await confirmBox(`Tenere entrambe le versioni (prima la ${op === 'bothMT' ? 'TUA poi la LORO' : 'LORO poi la TUA'}) in ${texts.length} conflitti di testo? I file vengono riscritti senza marcatori; i file senza marcatori ben formati restano com'è. I conflitti ad albero e di proprietà non sono toccati.\n\n${list}`)) return;
    setStatus('Risoluzione conflitti in corso...'); render();
    for (const f of texts) { f.text = f.merged || T.checkoutMerged; S.ui.buf[f.path] = undefined; await svn(`resolve --accept working "${fwd(f.path)}"`, 300); svnResolve(f.path, 'working'); }
    return vmRefresh(`Conflitti di testo risolti: ${texts.length}.`);
  }
  if (op === 'resolved') {
    if (!await confirmBox(`Segnare come risolti ${texts.length} conflitti di testo (resolve --accept working)? Un file con ancora i marcatori di conflitto viene rifiutato.\n\n${list}`)) return;
    setStatus('Risoluzione conflitti in corso...'); render();
    for (const f of texts) { await svn(`resolve --accept working "${fwd(f.path)}"`, 300); svnResolve(f.path, 'working'); }
    return vmRefresh(`Conflitti di testo risolti: ${texts.length}.`);
  }
  if (!await confirmBox(op === 'mine' ? `Tenere la TUA versione in ${texts.length} conflitti di testo? Le modifiche arrivate dal server su questi file vengono scartate. I conflitti ad albero e di proprietà non sono toccati.\n\n${list}` : `Prendere la versione LORO (del server) in ${texts.length} conflitti di testo? Le TUE modifiche locali su questi file vengono scartate. I conflitti ad albero e di proprietà non sono toccati.\n\n${list}`)) return;
  setStatus('Risoluzione conflitti in corso...'); render();
  const mode = op === 'mine' ? 'mine-full' : 'theirs-full';
  for (const f of texts) { await svn(`resolve --accept ${mode} "${fwd(f.path)}"`, 300); svnResolve(f.path, mode); }
  await vmRefresh(`Conflitti di testo risolti: ${texts.length}.`);
}
async function vmSwitchOpen(refresh, mode) {
  if (!S.vm.wcPath.trim()) { setStatus('Nessuna working copy configurata.'); return render(); }
  if (refresh) S.swCache = false;
  S.vm.sw = { loading: true, error: '', mode: mode || 'switch' }; render();
  if (!S.swCache) { await svn('info --xml', 200); await svn('list --xml ^/branches', 400); await svn('list --xml ^/tags', 300); S.swCache = true; }   // cache per sessione: la seconda apertura e' immediata
  if (S.vm.sw) S.vm.sw.loading = false; render();
}
async function swOk(a) {
  const sw = S.vm.sw; if (!sw) return;
  const name = String(a.name || ''), item = SW_ITEMS.find(([n]) => n === name);
  if (!item || (sw.mode === 'merge' && name === S.branch)) { sw.error = "Elemento non valido: aggiorna l'elenco e riprova."; return render(); }
  (S.swRecent = (S.swRecent || []).filter(n => n !== name)).unshift(name); S.swRecent.length = Math.min(S.swRecent.length, 8);
  if (sw.mode === 'merge') return mgStart(name);
  if (name === S.branch) { sw.error = `La working copy è già su ${name}.`; return render(); }
  if (S.files.some(f => f.st !== 'N')) { S.vm.sw = null; S.vm.warn = { name }; return render(); }   // working copy sporca: avviso con il riepilogo
  return swGo(name);
}
async function swGo(name) {
  S.vm.sw = null; S.vm.warn = null;
  try {
    setStatus(`Switch a ${name} in corso...`); render();
    await svn(`switch --accept postpone ^/${name}`, 300);
    const paths = S.files.slice(0, 14).map(f => fwd(f.path));
    const lines = ["Updating '.':", ...paths.map((p, i) => (name === 'branches/feature-coupon' && i === 2 ? 'C    ' : i % 5 === 4 ? 'A    ' : 'U    ') + p)];
    for (let i = 0; i < 18; i++) lines.push('U    Web/Content/site-' + i + '.css');
    await progRun('switch', 'Switch a ' + name, 'Switch in corso...', [...lines, `Updated to revision ${S.headRev}.`]);
    S.branch = name; S.wcRev = S.headRev;
    const n = S.prog.conflicts;
    await vmRefresh(`Switch a ${name} completato (revisione ${S.wcRev}). Se Visual Studio lo chiede, ricarica la solution.`, true);
    progDone(true, n ? `Switch a ${name} completato (revisione ${S.wcRev}): completato con ${n} conflitti.` : `Switch a ${name} completato (revisione ${S.wcRev}).`, n);
  } catch (e) { if (e.cancelled) return render(); setStatus('Errore switch: ' + e.message); progDone(false, 'Errore switch: ' + e.message); render(); }
}
// SVN Branch/Tag: stesse regole del backend (nome, esistente, errore chiaro nel dialogo), poi svn copy e, se spuntato, lo switch di sempre
function btOpen(a) {
  if (!S.vm.wcPath.trim()) { setStatus('Nessuna working copy configurata.'); return render(); }
  S.vm.sw = null; S.vm.bt = { kind: a.kind === 'tag' ? 'tag' : 'branch', error: '', busy: false }; render();
}
async function btOk(a) {
  const b = S.vm.bt; if (!b) return;
  const name = String(a.name || ''), kind = a.kind === 'tag' ? 'tag' : 'branch', path = (kind === 'tag' ? 'tags/' : 'branches/') + name;
  b.error = !name ? 'Inserisci il nome.' : name !== name.trim() ? 'Il nome non può iniziare o finire con spazi.'
    : /[\\:*?"<>|]/.test(name) ? 'Il nome contiene caratteri non validi: \\ : * ? " < > |'
    : name.split('/').some(s => !s || s === '.' || s === '..') ? 'Il nome non è valido: niente / iniziali o finali, segmenti vuoti, "." o "..".'
    : a.source === 'rev' && !(+String(a.rev).replace(/^r/i, '') > 0) ? 'Numero di revisione non valido.'
    : SW_ITEMS.some(i => i[0] === path) ? `${path} esiste già nel repository: scegli un altro nome.` : '';
  if (b.error) return render();
  b.busy = true; render();
  await svn(`copy ${a.source === 'wc' ? '.' : (a.source === 'rev' ? '-r ' + String(a.rev).replace(/^r/i, '') + ' ' : '') + '^/' + S.branch} ^/${path} -m "${a.message}"`, 700);
  S.headRev += 1; S.vm.bt = null;
  SW_ITEMS.push([path, kind, S.headRev, 'mrossi', 0]); SW_ITEMS.sort((x, y) => x[0].localeCompare(y[0], 'en', { numeric: true }));
  setStatus(`${path} creato sul server.`);
  if (a.switch) { if (S.files.some(f => f.st !== 'N')) { S.vm.warn = { name: path }; return render(); } return swGo(path); }
  render();
}
// Avanzamento modale (switch, merge, update, cleanup): righe di svn in streaming, barra indeterminata + contatore, resta aperta con il riepilogo.
const progKind = l => { const m = /^([ ADUCGER][ UCGM][ B][ C])\s+\S/.exec(l); return m ? (m[1].includes('C') ? 'C' : /^[ADGR]/.test(m[1]) ? m[1][0] : 'U') : /^Reverted /.test(l) ? 'R' : 'i'; };
async function progRun(op, title, phase, lines) {
  S.prog = { op, title, phase, origin: op === 'merge' ? 'log' : 'changes', running: true, ok: false, processed: 0, conflicts: 0, omitted: 0, lines: [], summary: '', conflictPaths: [], cancellable: op !== 'cleanup', cancelling: false, cancelled: false }; render();
  for (const l of lines) {
    await sleep(60);
    const p = S.prog, k = progKind(l);
    if (k !== 'i') p.processed++;
    if (k === 'C') { p.conflicts++; p.conflictPaths.push(l.trim().replace(/^\S+\s+/, '')); }
    p.lines.push({ k, t: l }); if (p.lines.length > 300) { p.lines.shift(); p.omitted++; }
    render();
    if (p.cancelling) return progCancelled(p);
  }
}
// Annulla (switch, merge, update): svn terminato, per switch/update un cleanup normale, poi avviso + passi proposti. Lancia per fermare l'operazione che ha chiamato progRun.
async function progCancelled(p) {
  const merge = p.op === 'merge', what = merge ? 'Merge annullato' : p.op === 'switch' ? 'Switch annullato' : 'Update annullato';
  if (!merge) { p.phase = 'Cleanup in corso...'; p.lines.push({ k: 'i', t: 'Cleanup in corso...' }); render(); await sleep(400); }
  p.cancelling = false; p.cancelled = true;
  p.actions = merge ? [{ label: 'Revert delle modifiche del merge', cmd: 'progressRevertMerge' }, { label: 'Lascia così', cmd: 'progressClose' }]
    : [...(p.op === 'update' ? [{ label: 'Riprova update', cmd: 'update' }] : []), { label: 'Cleanup…', cmd: 'cleanup' }];
  progDone(false, merge ? `${what} dopo ${p.processed} elementi già applicati: restano modifiche parziali nella working copy. Puoi annullarle con un revert oppure lasciarle così.`
    : `${what} dopo ${p.processed} elementi già applicati. La working copy può essere rimasta a metà o sporca: è stato eseguito un cleanup normale. Scegli come proseguire, oppure apri il Cleanup con le opzioni.`);
  throw Object.assign(new Error('annullato'), { cancelled: true });
}
function vmOpCancel() { const p = S.prog; if (p && p.running && p.cancellable && !p.cancelling) { p.cancelling = true; render(); } }
function progDone(ok, summary, conflicts) { const p = S.prog; if (!p) return; p.running = false; p.cancellable = false; p.ok = ok; p.phase = ''; p.summary = summary; if (conflicts != null) p.conflicts = conflicts; render(); }
function vmProgressClose(a) {
  S.prog = null;
  if (S.vm.cleanupBack) { S.vm.warn = { name: S.vm.cleanupBack }; S.vm.cleanupBack = null; }
  if (a && a.conflicts) { S.ui.statusOpen = true; S.ui.view = 'dock'; S.ui.seOpen = false; S.ui.menu = null; }
  render();
}
function vmCommitWarn(act) { S.vm.cwarn = null; if (act === 'cancel') return render(); return vmCommit(false, act === 'add'); }
function vmWarn(act) {
  const w = S.vm.warn; if (!w) return;
  if (act === 'go') return swGo(w.name);
  S.vm.warn = null;
  if (act === 'cleanup') { S.vm.cl = { from: w.name }; S.vm.cleanupBack = w.name; }
  render();
}
// SVN Merge: revisioni finte per sorgente (come mergeinfo + log); U aggiorna, A aggiunge, D elimina, C va in conflitto. Il merge parte solo da una working copy pulita.
// 'T' = conflitto ad albero: il ramo ha spostato il file, trunk intanto lo ha modificato. Terzo elemento: testo del file aggiunto, o come nasce il conflitto.
function cartMerge(f) {
  const m = /^ *return View\((?:"Cart", )?order\);$/m.exec(f.text), mine = m ? m[0] : f.text.split('\n').pop(), theirs = '            return View(order ?? new Order());';
  f.merged = f.text.replace(mine, () => '            return View("Cart", order ?? new Order());');
  f.text = f.text.replace(mine, () => `<<<<<<< .working\n${mine}\n=======\n${theirs}\n>>>>>>> .merge-right.r116`);
}
const mgAct = k => k === 'U' || k === 'C' ? 'M' : k === 'T' ? 'D' : k;
const MG = {
  'branches/feature-payments': [
    { rev: 112, author: 'gverdi', days: 21, msg: 'Pagamenti: aggiunge i rimborsi', files: [['A', 'Core\\Payments\\RefundService.cs', 'namespace Acme.Shop.Core.Payments\n{\n    public class RefundService { }\n}']] },
    { rev: 114, author: 'gverdi', days: 19, msg: 'Ordine: mostra il rimborso', files: [['U', 'Core\\Models\\Order.cs']] },
    { rev: 116, author: 'mrossi', days: 17, msg: 'Sposta pagamenti e magazzino in cartelle proprie', files: [['A', 'Core\\Payments\\PaymentGateway.cs', T.payBase], ['A', 'Core\\Stock\\InventoryService.cs', T.invBase], ['T', 'Core\\Services\\PaymentGateway.cs'], ['T', 'Core\\Services\\InventoryService.cs'], ['C', 'Web\\Controllers\\CartController.cs', cartMerge]] },
  ],
  'branches/feature-coupon': [
    { rev: 126, author: 'lbianchi', days: 6, msg: 'Coupon: modello e regole di scadenza', files: [['U', 'Core\\Models\\Order.cs'], ['A', 'Core\\Models\\CouponRule.cs']] },
    { rev: 128, author: 'mrossi', days: 5, msg: 'OrderService applica il coupon al totale', files: [['U', 'Core\\Services\\OrderService.cs']] },
    { rev: 129, author: 'lbianchi', days: 4, msg: 'Checkout: mostra lo sconto sul riepilogo', files: [['C', 'Web\\Controllers\\CheckoutController.cs'], ['U', 'Web\\Views\\Cart\\Index.cshtml']] },
    { rev: 131, author: 'gverdi', days: 2, msg: 'Rimuove il vecchio calcolatore prezzi', files: [['D', 'Core\\Services\\LegacyPriceCalculator.cs']] },
  ],
  'branches/release-2.1': [{ rev: 125, author: 'mrossi', days: 8, msg: 'Release 2.1: corregge arrotondamento IVA', files: [['U', 'Core\\Services\\OrderService.cs']] }],
};
// Le modifiche pendenti (M, A, D, R) non bloccano: il merge chiede conferma e salva prima una copia di sicurezza che "Annulla merge" ripristina. Bloccano conflitti e file mancanti.
const mgBlocked = () => { const n = S.files.filter(f => ['!', 'C'].includes(f.st)).length; return n ? `La working copy ha ${n} elementi in conflitto, mancanti o a metà: dopo un merge non si possono ripristinare in modo affidabile. Risolvili (Changes) oppure fai Revert, poi riprova.` : ''; };
const mgDirty = () => S.files.filter(f => ['M', 'A', 'D', 'R'].includes(f.st));
const mgEligible = name => (MG[name] || []).filter(r => !(S.mgDone || []).some(d => d.name === name && d.revs.includes(r.rev)));
const mgRevs = m => m.sel.length ? m.sel.slice().sort((a, b) => a - b) : mgEligible(m.name).map(r => r.rev).sort((a, b) => a - b);
const mgLabel = (m, revs) => !m.sel.length ? (revs.length > 1 ? `r${revs[0]}-r${revs[revs.length - 1]}` : `r${revs[0]}`) : revs.length <= 6 ? revs.map(r => 'r' + r).join(', ') : `r${revs[0]}-r${revs[revs.length - 1]} (selezione di ${revs.length} revisioni)`;
// messaggio di commit dopo il merge, come TortoiseSVN: intervalli (1,3-5) e, per ogni revisione, "........" + "rN | autore | messaggio"
const mgRanges = revs => { const out = []; let s = null, p = null; const fl = () => { if (s != null) out.push(s === p ? '' + s : s + '-' + p); }; for (const r of revs) { if (p != null && r === p + 1) { p = r; continue; } fl(); s = p = r; } fl(); return out.join(','); };
const mgCommitText = (name, revs) => (__mockBridge.getLang() === 'en' ? `Merged revision(s) ${mgRanges(revs)} from ${name}:` : `Unite le revisioni ${mgRanges(revs)} da ${name}:`) +
  revs.map(r => { const e = (MG[name] || []).find(x => x.rev === r); return '\n........\nr' + r + (e ? ` | ${e.author} | ${e.msg}` : ''); }).join('');
function mgResult(m, mode, revs) {
  const fl = new Map();
  for (const r of MG[m.name] || []) if (revs.includes(r.rev)) for (const [k, p] of r.files) fl.set(p, k);
  const items = [...fl].map(([p, k]) => ({ a: k === 'U' ? 'M' : k === 'T' ? 'C' : k, p: fwd(p) })), n = k => items.filter(i => i.a === k).length;
  const res = { mode, revs: mgLabel(m, revs), counts: { updated: n('M'), added: n('A'), deleted: n('D'), merged: 0, conflicted: n('C') }, items, skipped: 0 };
  if (mode === 'preview') {   // anteprima per revisione: i file di ogni revisione (svn log -v) e i conflitti del dry-run complessivo
    res.byRev = revs.map(rv => { const e = (MG[m.name] || []).find(x => x.rev === rv); const files = (e ? e.files : []).map(([k, p]) => ({ a: mgAct(k), p: fwd(p), ...(k === 'C' || k === 'T' ? { c: true } : {}) }));
      return { rev: rv, author: e ? e.author : '', msg: e ? String(e.msg).split('\n')[0] : '', files, more: 0, conflicts: files.filter(f => f.c).length }; });
  }
  return res;
}
// file coinvolti dalla scelta (unione delle revisioni) o da una revisione scelta dal menu contestuale
function mgFilesSnap(m) {
  const revs = m.focus ? [m.focus] : m.sel.slice().sort((a, b) => a - b); if (!revs.length) return null;
  const map = new Map();
  for (const r of MG[m.name] || []) if (revs.includes(r.rev)) for (const [k, p] of r.files) { const a = mgAct(k), c = map.get(p); map.set(p, c ? { a: c.a === 'A' ? 'A' : a, n: c.n + 1 } : { a, n: 1 }); }
  const items = [...map].map(([p, v]) => ({ a: v.a, p: fwd(p), ...(v.n > 1 ? { n: v.n } : {}) })).sort((x, y) => x.p.localeCompare(y.p));
  return { subject: m.focus ? 'r' + m.focus : revs.length <= 6 ? revs.map(r => 'r' + r).join(', ') : `r${revs[0]}-r${revs[revs.length - 1]} (selezione di ${revs.length} revisioni)`, focus: !!m.focus, loading: false, error: '', items, files: items.length, more: 0 };
}
async function mgStart(name) {
  S.vm.sw = null; const m = S.lvm.merge = { name, loading: true, busy: false, error: '', blocked: '', sel: [], result: null, msg: 'Lettura delle revisioni da unire...' };
  S.ui.logOpen = true; S.ui.active = '__log'; S.ui.view = 'doc'; S.ui.seOpen = false; S.ui.menu = null; render();
  try {
    await svn(`mergeinfo --show-revs eligible ^/${name}`, 700);
    const el = mgEligible(name); if (el.length) await svn(`log --xml -v -r ${el[el.length - 1].rev}:${el[0].rev} ^/${name}`, 400);
    m.blocked = mgBlocked(); m.msg = el.length ? `${el.length} revisioni da unire.` : `Nessuna revisione da unire: ${name} è già allineato.`;
  } catch (e) { m.error = 'Errore: ' + e.message; }
  m.loading = false; render();
}
// Revisioni miste (dopo un commit): svn rifiuta il merge (E195020); l'errore offre "SVN Update ora".
const MIXED_ERR = 'La working copy è a revisioni miste: esegui SVN Update e riprova.\nsvn: E195020: Cannot merge into mixed-revision working copy';
async function mgRevertAll() {   // "SVN Revert di tutto..." dall'avviso: conferma con l'elenco, poi il merge si puo' rifare
  const t = S.files.filter(f => IS_REV.includes(f.st));
  if (!t.length) { setStatus('Nessun elemento idoneo per SVN Revert.'); return render(); }
  if (!await confirmBox(`Annullare le modifiche locali su ${t.length} elementi?\n\n${listForConfirm(t)}\n\nLe modifiche andranno perse e l'operazione non è annullabile.`)) return;
  setStatus('Revert in corso...'); render();
  await svn(`revert --depth infinity --targets (${t.length} elementi)`, 500); t.forEach(f => svnRevert(f.path));
  S.vm.mergeBanner = null;
  const m = S.lvm.merge; if (m) { m.result = null; m.error = ''; m.blocked = mgBlocked(); }
  await vmRefresh(`Revert completato su ${t.length} elementi.`, false);
}
async function mgUpdate() {   // "SVN Update ora" dall'errore di revisioni miste: update, poi ricalcola le revisioni da unire
  const m = S.lvm.merge; if (!m) return;
  await vmUpdate();
  m.error = ''; m.blocked = mgBlocked(); render();
}
async function mgPreview() {
  const m = S.lvm.merge; if (!m || m.busy || m.loading) return;
  m.busy = true; m.error = ''; m.result = null; render();
  try { m.blocked = mgBlocked(); if (S.mixed) throw new Error(MIXED_ERR); const revs = mgRevs(m); await svn(`merge --dry-run --accept postpone ${m.sel.length ? '-c ' + revs.join(',') + ' ' : ''}^/${m.name}`, 700); m.result = mgResult(m, 'preview', revs); m.msg = 'Anteprima completata.'; }
  catch (e) { m.error = 'Errore: ' + e.message; }
  m.busy = false; render();
}
async function mgRun(all) {
  const m = S.lvm.merge; if (!m || m.busy || m.loading) return;
  if (!all && !m.sel.length) { m.error = 'Seleziona almeno una revisione da unire.'; return render(); }
  m.busy = true; m.error = ''; render();
  try {
    m.blocked = mgBlocked(); if (m.blocked) { m.busy = false; return render(); }
    if (S.mixed) throw new Error(MIXED_ERR);
    S.mgPre = null;
    const dirty = mgDirty();
    if (dirty.length) {   // avviso con i file in comune e copia di sicurezza prima di toccare qualcosa
      const touched = new Set(); for (const r of MG[m.name] || []) if (all || m.sel.includes(r.rev)) for (const [, p] of r.files) touched.add(p);
      const overlap = dirty.filter(f => touched.has(f.path)).map(f => fwd(f.path));
      await svn('merge --dry-run --accept postpone ^/' + m.name, 500);
      if (!await confirmBox(`La working copy ha ${dirty.length} elementi con modifiche non committate.\n\nIl merge verrà fatto sopra le tue modifiche. Prima ne salvo una copia di sicurezza (cartella .svn-assist\\backups della working copy): "Annulla merge" le ripristinerà com'erano. Se poi committi, finiscono nello stesso commit del merge (a meno che tu scelga solo alcuni file).` +
        (overlap.length ? `\n\nATTENZIONE: il merge tocca ${overlap.length} file che hai già modificato, quindi c'è rischio di conflitti: ${overlap.slice(0, 8).join(', ')}` : '') + '\n\nUnire comunque?')) { m.msg = 'Merge non eseguito: le modifiche pendenti non sono state toccate.'; m.busy = false; return render(); }
      S.mgPre = dirty.map(f => ({ path: f.path, st: f.st, text: f.text }));
    }
    const pick = all ? [] : m.sel.slice(); let revs = all ? mgEligible(m.name).map(r => r.rev).sort((a, b) => a - b) : pick.sort((a, b) => a - b);
    const allRevs = revs, cIdx = revs.findIndex(rv => (MG[m.name] || []).some(r => r.rev === rv && r.files.some(([k]) => k === 'C' || k === 'T')));
    if (!S.mgKeepGoing && cIdx >= 0 && cIdx < revs.length - 1) revs = revs.slice(0, cIdx + 1);   // un conflitto a meta': si ferma DOPO la revisione in conflitto, le successive restano da unire
    const probe = { name: m.name, sel: pick }, label = mgLabel(probe, allRevs);
    await svn(`merge --accept postpone ${all ? '' : '-c ' + revs.join(',') + ' '}^/${m.name}`, 300);
    const mlines = [`--- Merging r${revs[0]} through r${revs[revs.length - 1]} into '.':`];
    for (const r of MG[m.name]) if (revs.includes(r.rev)) for (const [k, p] of r.files) mlines.push((k === 'T' ? '   C ' : k === 'C' ? 'C    ' : k === 'A' ? 'A    ' : k === 'D' ? 'D    ' : 'U    ') + fwd(p));
    mlines.push("--- Recording mergeinfo for merge of r" + revs[0] + " into '.':", ' U   .');
    await progRun('merge', 'Merge da ' + m.name, 'Merge in corso...', mlines);
    const res = mgResult(probe, 'merge', revs); m.result = res;
    for (const r of MG[m.name]) if (revs.includes(r.rev)) for (const [k, p, x] of r.files) {
      let f = fileBy(p);
      if (k === 'A') { if (!f) S.files.push(F(p, 'A', null, x || `// ${base(p)}: aggiunto dal merge di ${m.name}\n`)); else f.st = 'A'; }
      else if (f && k === 'T') { f.st = 'C'; f.tree = true; }
      else if (f && k === 'D') { f.st = 'D'; f.text = null; }
      else if (f && k === 'C') { f.st = 'C'; if (x) x(f); else { f.text = T.checkoutConf; f.merged = T.checkoutMerged; } S.ui.buf[f.path] = undefined; f.cfl = { kind: 'merge', old: Math.min(...revs) - 1, neu: r.rev }; }
      else if (f && f.st !== 'C') { f.st = 'M'; f.text = (f.base || '') + `\n// unito da ${m.name}`; }
    }
    (S.mgDone = S.mgDone || []).push({ name: m.name, revs });
    const stoppedMid = revs.length < allRevs.length;
    if (stoppedMid) {   // merge fermo: stato salvato (nella demo in memoria), banner "Merge interrotto" con Continua / Annulla
      S.pendMerge = { name: m.name, revs: allRevs, applied: revs.slice(), conflictRev: revs[revs.length - 1] };
      S.vm.mergeBanner = null;
      m.sel = []; m.msg = pendText().applied;
      await vmRefresh(L('Merge fermato da un conflitto: risolvi i conflitti qui sotto, poi "Continua merge".', 'Merge stopped by a conflict: resolve the conflicts below, then "Continue merge".'), false);
      progDone(false, L(`Merge fermo alla r${revs[revs.length - 1]} per conflitto: applicate ${revs.length} di ${allRevs.length}, rimaste ${allRevs.length - revs.length}. Cosa fare è scritto in Changes.`, `Merge stopped at r${revs[revs.length - 1]} because of a conflict: ${revs.length} of ${allRevs.length} applied, ${allRevs.length - revs.length} remaining. What to do is written in Changes.`), res.counts.conflicted);
      m.busy = false; return render();
    }
    const text = `Merge ${label} da ^/${m.name}`, ctext = mgCommitText(m.name, revs);
    S.vm.mergeBanner = { text: `${text}: rivedi le modifiche e committa, oppure annulla il merge. Messaggio del merge disponibile nei Recenti.`, conflicts: res.counts.conflicted };
    S.recentMsgs = [ctext].concat(S.recentMsgs.filter(x => x !== ctext)).slice(0, 25);   // il messaggio (stile TortoiseSVN) va in cima ai Recenti, non nel campo
    m.sel = []; m.msg = res.counts.conflicted ? `Merge eseguito, da committare. Conflitti da risolvere in Changes: ${res.counts.conflicted}.` : 'Merge eseguito, da committare.';
    await vmRefresh(res.counts.conflicted ? `Merge completato: ${res.counts.conflicted} file in conflitto da risolvere.` : 'Merge completato: rivedi le modifiche e committa.', false);
    progDone(true, res.counts.conflicted ? `Merge completato con ${res.counts.conflicted} conflitti: vanno risolti prima di committare.` : 'Merge completato: rivedi le modifiche e committa.', res.counts.conflicted);
  } catch (e) { if (!e.cancelled) { m.error = 'Errore: ' + e.message; progDone(false, 'Errore: ' + e.message); } }
  m.busy = false; render();
}
// Merge fermo a meta' (S.pendMerge): testi come PendingMergeDto del backend
const revsText = rs => rs.length <= 6 ? rs.map(r => 'r' + r).join(', ') : `r${rs[0]}, r${rs[1]} … r${rs[rs.length - 1]} (${rs.length} ${L('revisioni', 'revisions')})`;
function pendText() {
  const p = S.pendMerge, rem = p.revs.filter(r => !p.applied.includes(r)), nc = S.files.filter(f => f.st === 'C').length;
  const rest = rem.length <= 4 ? rem.map(r => 'r' + r).join(', ') : `r${rem[0]}…r${rem[rem.length - 1]}`;
  return { rem, nc, rest,
    applied: L(`Applicate ${p.applied.length} di ${p.revs.length}: ${revsText(p.applied)}; ferma alla r${p.conflictRev} per conflitto${nc ? ` in ${nc} file` : ''}.`, `Applied ${p.applied.length} of ${p.revs.length}: ${revsText(p.applied)}; stopped at r${p.conflictRev} because of a conflict${nc ? ` in ${nc} files` : ''}.`) };
}
async function mgContinue() {
  const p = S.pendMerge; if (!p) return;
  const { rem, nc } = pendText();
  if (nc) { setStatus(L(`Restano ${nc} file in conflitto: risolvili e segnali come risolti, poi premi "Continua merge".`, `${nc} files are still in conflict: resolve them and mark them as resolved, then press "Continue merge".`)); return render(); }
  const lines = [];
  for (const r of MG[p.name]) if (rem.includes(r.rev)) for (const [k, f] of r.files) lines.push((k === 'A' ? 'A    ' : k === 'D' ? 'D    ' : 'U    ') + fwd(f));
  await svn(`merge --accept postpone -c ${rem.join(',')} ^/${p.name}`, 300);
  await progRun('merge', 'Merge da ' + p.name, L('Continuo il merge...', 'Continuing the merge...'), lines);
  for (const r of MG[p.name]) if (rem.includes(r.rev)) for (const [k, f] of r.files) {
    const x = fileBy(f);
    if (k === 'A') { if (!x) S.files.push(F(f, 'A', null, `// ${base(f)}: aggiunto dal merge di ${p.name}\n`)); else x.st = 'A'; }
    else if (x && k === 'D') { x.st = 'D'; x.text = null; }
    else if (x && x.st !== 'C') { x.st = 'M'; x.text = (x.base || '') + `\n// unito da ${p.name}`; }
  }
  (S.mgDone = S.mgDone || []).push({ name: p.name, revs: rem });
  const ctext = mgCommitText(p.name, p.revs);
  S.vm.mergeBanner = { text: `Merge ${mgLabel({ sel: [] }, p.revs)} da ^/${p.name}: rivedi le modifiche e committa, oppure annulla il merge. Messaggio del merge disponibile nei Recenti.`, conflicts: 0 };
  S.recentMsgs = [ctext].concat(S.recentMsgs.filter(x => x !== ctext)).slice(0, 25);
  S.pendMerge = null;
  await vmRefresh('Merge completato: rivedi le modifiche e committa.', false);
  progDone(true, 'Merge completato: rivedi le modifiche e committa.', 0);
  const m = S.lvm.merge; if (m) { m.msg = 'Merge eseguito, da committare.'; m.sel = []; }
  render();
}
async function mgDiscard() {
  const p = S.pendMerge; if (!p) return;
  if (!await confirmBox(L(`Scartare lo stato del merge interrotto da ${p.name}? Le ${p.applied.length} revisioni già applicate restano nella working copy, ma "Continua merge" non sarà più disponibile.`, `Discard the state of the merge interrupted from ${p.name}? The ${p.applied.length} revisions already applied stay in the working copy, but "Continue merge" will no longer be available.`))) return;
  S.pendMerge = null; setStatus(L('Stato del merge interrotto scartato.', 'State of the interrupted merge discarded.')); render();
}
async function mgUndo() {
  const t = S.files.filter(f => IS_REV.includes(f.st));
  if (!t.length || !(S.vm.mergeBanner || S.pendMerge)) { S.vm.mergeBanner = null; setStatus('Nessun elemento idoneo per SVN Revert.'); return render(); }
  const pre = S.mgPre;
  if (!await confirmBox(pre ? `Annullare il merge? Le modifiche del merge vengono tolte e le tue ${pre.length} modifiche pendenti di prima del merge vengono ripristinate (copia di sicurezza in .svn-assist\\backups).\n\nElementi con modifiche locali ora: ${t.length}\n\n${listForConfirm(t)}`
    : `Annullare il merge? Tutte le modifiche locali della working copy (${t.length} elementi) tornano allo stato di BASE.\n\n${listForConfirm(t)}\n\nL'operazione non è annullabile.`)) return;
  setStatus('Annullamento del merge in corso...'); render();
  await svn('revert --depth infinity .', 600); t.forEach(f => svnRevert(f.path));
  if (pre) { setStatus('Ripristino delle modifiche pendenti...'); render(); await svn('patch .svn-assist/backups/pre-merge/changes.patch', 400); for (const p of pre) { const f = fileBy(p.path); if (f) { f.st = p.st; f.text = p.text; } } S.mgPre = null; }
  S.vm.mergeBanner = null; S.pendMerge = null; S.mgDone = (S.mgDone || []).slice(0, -1);
  const m = S.lvm.merge; if (m) { m.result = null; m.sel = []; m.blocked = mgBlocked(); }
  await vmRefresh(pre ? `Merge annullato: le tue ${pre.length} modifiche pendenti sono state ripristinate.` : `Merge annullato: ${t.length} elementi ripristinati.`, false);
}
async function vmCleanup() {   // un solo punto d'ingresso: la finestra delle opzioni
  if (!S.vm.wcPath.trim()) { setStatus('Nessuna working copy configurata.'); return render(); }
  S.vm.cl = { from: '' }; render();
}
function vmCleanupCancel() {
  S.vm.cl = null;
  if (S.vm.cleanupBack) { S.vm.warn = { name: S.vm.cleanupBack }; S.vm.cleanupBack = null; }
  render();
}
async function vmCleanupRun(a) {
  const destructive = a.unversioned || a.ignored || a.revert;
  if (!S.vm.cl || (destructive && !a.confirmed) || !(a.status || a.vacuum || a.externals || a.unversioned || a.ignored || a.revert)) return;
  S.vm.cl = null;
  try {
    setStatus('Cleanup in corso...'); render();
    await svn('cleanup' + (a.unversioned ? ' --remove-unversioned' : '') + (a.ignored ? ' --remove-ignored' : '') + (a.vacuum ? ' --vacuum-pristines' : '') + (a.externals ? ' --include-externals' : ''), 300);
    const lines = [];
    if (a.unversioned) S.files.filter(f => f.st === '?').forEach(f => lines.push('D         ' + fwd(f.path)));
    if (a.ignored) lines.push('D         Web/obj', 'D         Web/bin', 'D         Core/obj');
    if (a.revert) S.files.filter(f => IS_REV.includes(f.st)).forEach(f => lines.push(`Reverted '${fwd(f.path)}'`));
    await progRun('cleanup', 'SVN Cleanup', 'Cleanup in corso...', lines);
    if (a.unversioned) S.files = S.files.filter(f => f.st !== '?');
    if (a.revert) S.files.filter(f => IS_REV.includes(f.st)).forEach(f => svnRevert(f.path));
    await vmRefresh('Cleanup completato.');
    progDone(true, 'Cleanup completato.');
  } catch (e) { setStatus('Errore cleanup: ' + e.message); progDone(false, 'Errore cleanup: ' + e.message); render(); }
}

// ---------- view model: Log / History (specchio di SvnLogToolWindowData) ----------
async function lvmLoad(limit) {
  const l = S.lvm; limit = limit || 50;
  if (!l.path.trim()) { l.msg = 'Inserisci il percorso della working copy.'; return render(); }
  try {
    l.msg = 'Caricamento log...'; render();
    await svn(`log --xml -l ${limit}`, 700);
    if (l.path.trim().replace(/\\$/, '').toLowerCase() !== WC.toLowerCase()) throw new Error(`svn: E155007: '${l.path}' is not a working copy`);
    l.limit = limit; l.entries = S.log.slice(0, limit); l.canMore = l.entries.length >= limit;
    l.msg = l.entries.length ? `${l.entries.length} revisioni caricate.` : 'Nessuna revisione trovata.';
  } catch (e) { l.msg = 'Errore: ' + e.message; }
  render();
}
const lvmMore = () => lvmLoad(Math.max(S.lvm.limit, 50) + 50);
async function lvmSelect(rev) {
  const l = S.lvm; l.sel = rev; l.diff = 'Caricamento diff...'; l.msg = `Caricamento diff per revisione ${rev}...`; render();
  try { await svn(`diff -c ${rev}`, 450); const e = S.log.find(x => x.rev === rev); l.diff = e && e.diff.trim() ? e.diff : '(nessuna differenza testuale per questa revisione)'; l.msg = `Diff revisione ${rev} caricato.`; }
  catch (e) { l.diff = 'Errore nel caricamento del diff: ' + e.message; l.msg = 'Errore diff: ' + e.message; }
  render();
}
async function openLog() {
  S.ui.logOpen = true; S.ui.active = '__log'; S.ui.view = 'doc'; S.ui.seOpen = false; S.ui.menu = null; render();
  if (S.solution && S.solution.inWc && S.lvm.path.toLowerCase() !== WC.toLowerCase()) { S.lvm.path = WC; await lvmLoad(50); }   // auto-detect della working copy
}

// ---------- file watcher (FileSystemWatcher + polling 1 s, debounce 800 ms) ----------
function fsEvent(path, what) {
  S.watch.pending = true; S.watch.last = Date.now(); S.watch.fire = Date.now(); S.watch.note = `${what}: ${path}`; render();
}
setInterval(async () => {
  const w = S.watch;
  if (w.pending && Date.now() - w.last >= 800 && S.ui.statusOpen && S.vm.wcPath && !S.vm.loading) { w.pending = false; logCmd('[watcher] modifica rilevata, refresh automatico'); await vmRefresh(); }
  if (w.fire && Date.now() - w.fire > 1800) { w.fire = 0; render(); }
}, 400);
function saveFile(path) {
  const f = fileBy(path), buf = S.ui.buf[path]; if (!f || buf == null) return;
  if (f.text === buf) return toast('Nessuna differenza da salvare');
  f.text = buf;
  if (f.st === 'N' && f.text !== f.base) f.st = 'M'; else if (f.st === 'M' && f.text === f.base) f.st = 'N';
  toast('File salvato su disco: ' + path);
  fsEvent(path, 'FileSystemWatcher: modificato');
}
async function simulateChange() {
  const k = S.simStep++ % 3;
  if (k === 0) {
    const f = S.files.find(x => x.st === 'N' && x.path.endsWith('.cs')) || S.files.find(x => x.st === 'M' && x.path.endsWith('.cs'));
    f.text = (f.text || '') + `\n// modifica simulata ${pad(new Date().getMinutes())}:${pad(new Date().getSeconds())}`;
    if (f.st === 'N') f.st = 'M'; S.ui.buf[f.path] = undefined; fsEvent(f.path, 'modificato');
  } else if (k === 1) {
    const n = 'tools\\debug-' + (S.simStep) + '.log';
    S.files.push(F(n, '?', null, 'log temporaneo'));
    fsEvent(n, 'creato');
  } else {
    const f = S.files.find(x => x.st === 'N' && x.path !== 'Acme.Shop.sln' && !x.path.endsWith('.cs')) || S.files.find(x => x.st === 'N' && x.path !== 'Acme.Shop.sln');
    if (f) { f.st = '!'; f.text = null; fsEvent(f.path, 'eliminato da disco'); } else toast('Nessun file da eliminare');
  }
}

// =====================================================================
//  RENDER
// =====================================================================
function saveFocus() {
  const a = document.activeElement; if (!a || a === document.body) return null;
  return { id: a.id, act: a.dataset && a.dataset.act, arg: a.dataset && a.dataset.arg, model: a.dataset && a.dataset.model, s: a.selectionStart, e: a.selectionEnd };
}
function restoreFocus(f) {
  if (!f) return; let el = null;
  if (f.id) el = document.getElementById(f.id);
  if (!el && f.act) el = $$(`[data-act="${f.act}"]`).find(x => x.dataset.arg === f.arg);
  if (el && el !== document.activeElement && !el.disabled) { el.focus(); try { if (f.s != null) el.setSelectionRange(f.s, f.e); } catch (e) { } }
}
function render() {
  if (mstack.length && mstack.some(m => m.el.querySelector('input:focus,textarea:focus,select:focus'))) { /* modali non vengono ricostruite */ }
  const f = saveFocus();
  document.body.classList.toggle('panel-closed', !S.ui.panelOpen);
  $('#btnPanel').setAttribute('aria-pressed', S.ui.panelOpen);
  shellLang();
  $('#vsBody').className = 'vs-body v-' + S.ui.view + (S.ui.seOpen ? ' se-open' : '');
  renderMenu(); renderSE(); renderDoc(); renderDock(); renderStatusBar(); renderSim(); renderSplash();
  restoreFocus(f);
  document.documentElement.dataset.theme = __mockBridge.theme.vs; __mockBridge.pushAll();
  $$('input[data-indet]').forEach(e => { e.indeterminate = true; });
}
function renderSplash() {
  let sp = $('#splash');
  if (S.restarting) {
    if (!sp) { sp = document.createElement('div'); sp.id = 'splash'; sp.style.cssText = 'position:absolute;inset:0;background:#2b1a40;z-index:80;display:grid;place-items:center;color:#fff;text-align:center'; sp.innerHTML = '<div><div style="font-size:26px;font-weight:300">Visual Studio</div><p><span class="spin"></span>Riavvio in corso...</p></div>'; $('#vs').style.position = 'relative'; $('#vs').appendChild(sp); }
  } else if (sp) sp.remove();
}
const MENUS = [['file', 'File', 'File'], ['edit', 'Modifica', 'Edit'], ['view', 'Visualizza', 'View'], ['proj', 'Progetto', 'Project'], ['build', 'Compila', 'Build'], ['dbg', 'Debug', 'Debug'], ['test', 'Test', 'Test'], ['tools', 'Strumenti', 'Tools'], ['ext', 'Estensioni', 'Extensions'], ['win', 'Finestra', 'Window'], ['help', '?', 'Help']];
const liveMenus = () => S.mode === 'guide' ? ['ext'] : ['file', 'tools', 'ext'];   // ai visitatori serve solo Estensioni > SVNAssist
function renderMenu() {
  const m = S.ui.menu, live = liveMenus();
  $('#menubar').innerHTML = MENUS.map(([id, it, en]) => {
    let dd = '';
    if (m === id) {
      if (id === 'file') dd = `<div class="dd" role="menu"><button data-act="openSolDlg" ${S.solution ? 'disabled' : ''}>Apri progetto/soluzione...<kbd>Ctrl+Maiusc+O</kbd></button><button data-act="closeSol" ${S.solution ? '' : 'disabled'}>Chiudi soluzione</button></div>`;
      if (id === 'tools') dd = `<div class="dd" role="menu"><button data-act="optionsOpen">Opzioni...</button></div>`;
      if (id === 'ext') dd = `<div class="dd" role="menu"><div class="sub"><button data-act="subToggle" aria-haspopup="true" aria-expanded="${S.ui.sub}">SVNAssist <span>&#9656;</span></button>${S.ui.sub ? `<div class="dd" role="menu">
          <button data-act="cmd" data-arg="status">SVN Changes</button><button data-act="cmd" data-arg="commit">Commit...</button><hr>
          <button data-act="cmd" data-arg="update">Update</button><button data-act="cmd" data-arg="log">Log / History</button></div>` : ''}</div></div>`;
    }
    return `<div class="${live.includes(id) ? '' : 'dummy'}"><button data-act="menu" data-arg="${id}" aria-haspopup="true" aria-expanded="${m === id}">${L(it, en)}</button>${dd}</div>`;
  }).join('');
  $('#solName').textContent = S.solution ? `${S.solution.name} · ${S.solution.dir}` : L('Nessuna soluzione', 'No solution');
}
function renderSE() {
  const el = $('#seTree');
  if (!S.solution) { el.innerHTML = `<div class="se-empty">${L('Nessuna soluzione aperta.', 'No solution open.')}<br><br><button class="btn primary" data-act="openSolDlg">${L('Apri una soluzione...', 'Open a solution...')}</button></div>`; $('#seNote').textContent = ''; return; }
  const vis = S.files.filter(f => f.text !== null || f.dir).sort((a, b) => a.path.toLowerCase().localeCompare(b.path.toLowerCase()));
  const tree = {};
  vis.forEach(f => { const seg = f.path.split('\\'); let n = tree; seg.forEach((s, i) => { if (i === seg.length - 1 && !f.dir) n[s] = f; else n = (n[s] = n[s] && !n[s].path ? n[s] : {}); }); });
  const draw = (n, depth, pre) => Object.keys(n).sort((a, b) => ((n[a].path ? 1 : 0) - (n[b].path ? 1 : 0)) || a.localeCompare(b)).map(k => {
    const v = n[k], pad_ = 6 + depth * 14;
    if (v.path) return `<button class="node ${S.ui.selFile === v.path ? 'sel' : ''}" style="padding-left:${pad_ + 14}px" data-act="openFile" data-arg="${esc(v.path)}" data-sectx="file|${esc(v.path)}"><span class="ic ${k.endsWith('.cs') ? 'cs' : 'cfg'}">${k.endsWith('.cs') ? 'C#' : '&#9679;'}</span>${esc(k)}</button>`;
    const fp = pre ? pre + '\\' + k : k; return `<div class="node" style="padding-left:${pad_}px" data-sectx="${depth === 1 && ['Core', 'Web'].includes(k) ? 'project' : 'folder'}|${esc(fp)}"><span class="ic fld">&#9662;</span><span class="fld">&#128193;</span> ${esc(k)}</div>` + draw(v, depth + 1, fp);
  }).join('');
  el.innerHTML = `<div class="node" data-sectx="solution|" style="padding-left:6px"><span class="ic">&#9662;</span><b>${L('Soluzione', 'Solution')} '${esc(S.solution.name)}'</b></div>` + draw(tree, 1, '');
  $('#seNote').textContent = '';
}
// Comandi "SVN" del tasto destro nell'editor: chi ha cambiato la riga del cursore (in fondo alla riga) e annulla le righe scelte
const edLine = (text, pos) => text.slice(0, pos).split('\n').length - 1;
function edBlame(f, line) {
  const l = (lines(f.text)[line] || '').trim();
  if (!lines(f.base).some(x => x.trim() === l)) return L(`Riga ${line + 1}: modifica locale non committata`, `Line ${line + 1}: local change, not committed`);
  const e = S.log.find(x => x.paths.some(p => p.p.endsWith('/' + fwd(f.path))) && x.diff.split('\n').some(d => d[0] === '+' && d.slice(1).trim() === l)) || S.log.find(x => x.rev === 118);
  return `r${e.rev} · ${e.author} · ${e.date.toLocaleDateString(L('it', 'en'))} · ${S.branch} · ${TR(e.msg)}`;
}
async function edRevert() {
  const f = fileBy(S.ui.active), ta = $('#edtext'); if (!f || !ta || f.base == null) return;
  const from = edLine(ta.value, ta.selectionStart), to = edLine(ta.value, Math.max(ta.selectionStart, ta.selectionEnd - 1)), out = [];
  let n = 0, block = [], hit = false, done = 0;
  const flush = () => { block.forEach(o => { if (o.t === (hit ? '-' : '+')) out.push(o.s); }); if (hit) done++; block = []; hit = false; };
  for (const o of lcsOps(lines(f.base), lines(ta.value))) {
    if (o.t === ' ') { flush(); out.push(o.s); n++; continue; }
    block.push(o); if (n >= from && n <= to) hit = true; if (o.t === '+') n++;
  }
  flush();
  if (!done) return toast(L('Nessuna modifica nelle righe scelte.', 'No changes in the selected lines.'));
  S.ui.blame = null; saveText(f, out.join('\n')); toast(L('Righe tornate com\'erano nell\'ultima versione SVN.', 'Those lines are back to the last SVN version.'));
}
function saveText(f, text) { f.text = text; S.ui.buf[f.path] = undefined; if (f.st === 'M' || f.st === 'N') f.st = f.text === f.base ? 'N' : 'M'; return vmRefresh(undefined, true); }
function drawBlame(f) {
  const b = S.ui.blame, ta = $('#edtext'), old = $('#blame'); if (old) old.remove();
  if (!b || !ta || b.path !== f.path) return;
  const w = document.createElement('canvas').getContext('2d'); w.font = getComputedStyle(ta).font;
  ta.parentNode.insertAdjacentHTML('beforeend', `<div id="blame" style="top:${8 + b.line * 18 - ta.scrollTop}px;left:${Math.min(ta.offsetLeft + 26 + w.measureText(lines(f.text)[b.line]).width - ta.scrollLeft, ta.offsetLeft + ta.clientWidth * .55)}px">${esc(edBlame(f, b.line))}</div>`);
}
function renderDoc() {
  const open = S.ui.open.filter(p => { const f = fileBy(p); return f && f.text !== null; });
  S.ui.open = open;
  if (S.ui.merge && (fileBy(S.ui.merge.path) || {}).st !== 'C') { if (S.ui.active === MRG) S.ui.active = S.ui.merge.back; S.ui.merge = null; }   // risolto in altro modo: la scheda si chiude
  const x = id => `<span data-act="closeTab" data-arg="${esc(id)}" title="${L('Chiudi', 'Close')}" style="margin-left:6px;color:var(--fg3)">&#10005;</span>`;
  const tab = (id, label) => `<button role="tab" aria-selected="${S.ui.active === id}" data-act="activate" data-arg="${esc(id)}">${esc(label)} ${x(id)}</button>`;
  $('#docTabs').innerHTML = open.map(p => tab(p, base(p))).join('') + (S.ui.logOpen ? tab('__log', S.lvm.merge ? L('Merge da ', 'Merge from ') + S.lvm.merge.name : 'SVN Log') : '') + S.ui.diffs.map(d => tab(d.id, d.title)).join('') + (S.ui.merge ? tab(MRG, 'Merge - ' + base(S.ui.merge.path)) : '');
  const body = $('#docBody');
  if (!body.firstChild) body.innerHTML = '<div id="docText" style="flex:1;display:flex;flex-direction:column;min-height:0"></div><div class="doc-frames" id="docFrames" hidden></div>';
  const fr = (S.ui.logOpen ? [['__log', 'log']] : []).concat(S.ui.diffs.map(d => [d.id, 'diff']));
  __mockBridge.syncFrames($('#docFrames'), fr, S.ui.active);
  const showFrame = fr.some(([id]) => id === S.ui.active);
  $('#docFrames').hidden = !showFrame; $('#docText').hidden = showFrame;
  if (showFrame) return;
  const text = $('#docText');
  if (S.ui.merge && S.ui.active === MRG) return renderMerge(text);
  const f = open.includes(S.ui.active) ? fileBy(S.ui.active) : null;
  if (!f) {
    text.innerHTML = `<div class="welcome"><h2>${L('Qui c\'è il tuo codice', 'Your code goes here')}</h2><p>${S.solution ? L('SVNAssist è il pannello a destra: elenca i file che hai modificato. Fai doppio click su un file per vedere cosa è cambiato.', 'SVNAssist is the panel on the right: it lists the files you changed. Double-click a file to see what is different.') : L('Apri una soluzione dal menu File per iniziare.', 'Open a solution from the File menu to start.')}</p></div>`;
    return;
  }
  const txt = S.ui.buf[f.path] != null ? S.ui.buf[f.path] : f.text;
  const n = txt.split('\n').length;
  text.innerHTML = `<div class="editor"><div class="gutter" id="gut">${Array.from({ length: n }, (_, i) => i + 1).join('\n')}</div><textarea id="edtext" spellcheck="false" aria-label="Editor ${esc(f.path)}">${esc(txt)}</textarea></div>
   <div class="ed-bar"><button class="btn sm" data-act="saveFile" data-arg="${esc(f.path)}">${L('Salva', 'Save')} (Ctrl+S)</button><span>${esc(f.path)} · ${L('stato SVN', 'SVN status')}: <b style="color:var(--st-${f.st === '?' ? 'U' : f.st === '!' ? 'X' : f.st === 'N' ? 'U' : f.st})">${f.st === 'N' ? L('invariato', 'unchanged') : esc(TR(STNAME[f.st]))}</b></span></div>`;
  drawBlame(f);
}
function traceHTML(v) {
  let h = '';
  if (v.dl) h += `<div class="dl"><b>GitHub Copilot: primo utilizzo</b> <span class="muted">(runtime ~100 MB, scaricato una volta sola)</span><div class="pbar"><i style="width:${v.dl.pct}%"></i></div>${esc(v.dl.label)}</div>`;
  if (v.trace.length) {
    h += `<div class="trace"><span class="muted">Catena provider <span class="tag info">dettaglio demo</span>:</span>` + v.trace.map((t, i) => {
      const cls = t.state === 'ok' ? 'ok' : t.state === 'fail' ? 'fail' : t.state === 'skip' ? 'skip' : t.state === 'run' ? 'run' : '';
      const txt = t.state === 'ok' ? `${t.name}: OK` : t.state === 'fail' ? `${t.name}: errore` : t.state === 'skip' ? `${t.name}: saltato (${t.detail})` : t.state === 'run' ? `<span class="spin"></span>${t.name}...` : t.name;
      return (i ? '<span class="muted">&rarr;</span>' : '') + `<span class="chip ${cls}" title="${esc(t.detail || '')}">${txt}</span>`;
    }).join('') + '</div>';
    const f = v.trace.filter(t => t.state === 'fail'); if (f.length) h += `<div class="small" style="color:var(--err)">${f.map(t => esc(t.name + ': ' + t.detail)).join('<br>')}</div>`;
  }
  return h;
}

function renderDock() {
  const d = $('#dock'), key = S.ui.statusOpen ? 'open' : 'closed-' + __mockBridge.getLang();
  if (d.__k === key) return;
  d.__k = key;
  if (!S.ui.statusOpen) { __mockBridge.syncFrames(null, [], null); d.innerHTML = `<div class="dock-empty">${L('Il pannello di SVNAssist è chiuso.', 'The SVNAssist panel is closed.')}<br><br><button class="btn primary" data-act="cmd" data-arg="status">${L('Apri SVN Changes', 'Open SVN Changes')}</button></div>`; return; }
  d.innerHTML = `<div class="dock-tabs"><button role="tab" aria-selected="true">SVN Changes</button><button class="x" data-act="statusClose" aria-label="${L('Chiudi', 'Close')} SVN Changes">&#10005;</button></div><div class="dock-body" id="dockBody"></div>`;
  __mockBridge.makeFrame($('#dockBody'), 'changes', null);
}
function renderStatusBar() {
  const b = $('#vsStatus'), inWc = S.solution && S.solution.inWc;
  b.className = 'vs-status';
  b.innerHTML = `<span>${S.vm.loading || S.vm.aiBusy ? '<span class="spin"></span>' + L('Operazione in corso...', 'Working...') : L('Pronto', 'Ready')}</span><span class="sp"></span>${inWc ? `<span>&#9095; ${esc(S.branch)} · r${S.wcRev}</span>` : ''}<span>SVNAssist ${esc($('#ver').textContent)}</span>`;
}
function renderSim() {
  const e = S.env, chain = resolveChain();
  const tg = (k, label, hint) => `<label class="tg"><input type="checkbox" data-act="env" data-arg="${k}" ${e[k] ? 'checked' : ''}><span>${label}${hint ? `<span class="hint">${hint}</span>` : ''}</span></label>`;
  const ghOnly = S.settings.aiendpoint && !isGhModels(S.settings.aiendpoint) ? `Il token GitHub NON viene inviato a ${(() => { try { return new URL(S.settings.aiendpoint).host; } catch (x) { return 'questo endpoint'; } })()}` : 'Il token GitHub va solo a Copilot e a models.github.ai';
  $('#simPanel').innerHTML = `
   <h3>Ambiente simulato</h3>
   ${tg('svn', 'SVN installato (svn.exe)', 'se no: al primo uso compare il prompt di installazione')}
   ${tg('winget', 'winget disponibile', 'se no: si apre la pagina di download')}
   ${tg('tortoise', 'TortoiseSVN installato', 'Show Diff apre TortoiseSVN invece del diff inline')}
   ${tg('ghInstalled', 'GitHub CLI installato (gh)')}
   ${tg('gh', 'GitHub CLI loggato (gh auth login)', 'token GitHub rilevato in automatico')}
   ${tg('copilotRuntime', 'Runtime Copilot già scaricato', 'in auto Copilot parte solo se già scaricato')}
   ${tg('claudeInstalled', 'Claude Code installato (claude.exe)')}
   ${tg('claudeLogin', 'Claude Code loggato')}
   ${tg('anthropicKey', 'Variabile ANTHROPIC_API_KEY impostata')}
   ${tg('failFirst', 'Simula errore del primo provider', 'mostra il fallback sul successivo')}
   ${tg('bigDiff', 'Simula diff molto grande', 'riassunto a blocchi da 12.000 caratteri')}
   ${tg('colleague', 'Simula: un collega ha committato', 'la revisione in basso diventa arancio, SVN Update la riporta verde')}
   <div class="note">&#128274; ${esc(ghOnly)}. Ogni credenziale va solo al proprio servizio.</div>
   <h3>Provider risolti (AiServiceFactory)</h3>
   <div class="chain">${chain.chain.length ? chain.chain.map(c => `<span class="chip ok">${esc(c.name)}</span>`).join(' &rarr; ') : '<span class="chip fail">nessun provider disponibile</span>'}<br><span class="small">AI Provider = <b>${esc(S.settings.aiprovider || '(vuoto)')}</b> · lingua = <b>${esc(S.settings.defaultlanguage)}</b></span></div>
   <h3>Aspetto</h3>
   <label class="tg">Tema di Visual Studio:&nbsp;<select data-act="vsTheme" style="width:auto">${[['dark', 'Scuro'], ['light', 'Chiaro'], ['blue', 'Blu']].map(([v, l]) => `<option value="${v}" ${__mockBridge.theme.vs === v ? 'selected' : ''}>${l}</option>`).join('')}</select></label>
   <div class="note">&#9432; Nel menu &quot;&#8943;&quot; di SVN Changes puoi scegliere il tema della sola finestra (Auto = segue Visual Studio).</div>
   <h3>Azioni</h3>
   <button class="btn" data-act="simChange">Simula modifica di un file</button>
   <button class="btn" data-act="restart">Riavvia Visual Studio</button>
   <button class="btn" data-act="reset">Reset demo</button>
   <label class="tg" style="margin-top:6px">Branch della working copy:&nbsp;<select data-act="branchSel" style="width:auto"><option ${S.branch === 'trunk' ? 'selected' : ''}>trunk</option><option ${S.branch === 'branches/feature-coupon' ? 'selected' : ''}>branches/feature-coupon</option></select></label>
   <div class="note">&#9432; "Riavvia VS" azzera i flag "una volta per sessione" (prompt svn.exe e prompt AI) senza cambiare i dati.<br>&#9432; Genera con AI / Migliora inviano all'AI solo le modifiche (<code>svn diff -U 0</code>) dei file <b>spuntati</b>.</div>
   <h3>Ultima catena provider (demo)</h3>
   <div class="chain">${traceHTML(S.vm) || '<span class="muted small">nessuna richiesta AI</span>'}</div>
   <h3>Comandi svn (log demo)</h3>
   <div class="cmdlog" id="cmdlog">${S.cmd.map(l => `<div>${l.startsWith('svn ') ? '<span class="c">$</span> ' : ''}${esc(l)}</div>`).join('')}</div>`;
  const cl = $('#cmdlog'); if (cl) cl.scrollTop = cl.scrollHeight;
}

// =====================================================================
//  PREREQUISITI (specchio di PrerequisitesService / PrerequisitesViewModel)
// =====================================================================
const WG = ' --accept-package-agreements --accept-source-agreements';
const P_SVN = 'C:\\Program Files\\SlikSvn\\bin\\svn.exe', P_TSVN = 'C:\\Program Files\\TortoiseSVN\\bin\\TortoiseProc.exe', P_GH = 'C:\\Program Files\\GitHub CLI\\gh.exe', P_CLAUDE = 'C:\\Users\\' + USER + '\\.local\\bin\\claude.exe';
// finestre console lanciate da ConsoleLauncher (simulate): comando esatto + output
const CONSOLES = {
  svn: { shell: 'cmd', cmd: 'winget install --id Slik.Subversion -e' + WG, wg: true, lines: ['Trovato Subversion [Slik.Subversion] Versione 1.14.2', 'Download in corso...', '  ██████████████████████████████  5.8 MB / 5.8 MB', 'Hash del programma di installazione verificato', 'Installazione completata'], apply: () => { S.env.svn = true; } },
  ghcli: { shell: 'cmd', cmd: 'winget install --id GitHub.cli -e' + WG, wg: true, lines: ['Trovato GitHub CLI [GitHub.cli] Versione 2.60.0', 'Download in corso...', 'Installazione completata'], apply: () => { S.env.ghInstalled = true; } },
  ghlogin: { shell: 'cmd', cmd: 'gh auth login --hostname github.com --git-protocol https --web', lines: ['! First copy your one-time code: 1A2B-3C4D', '- Press Enter to open github.com in your browser...'],
    inter: [{ label: 'Premi Invio (apre il browser)', lines: ['Apertura di https://github.com/login/device ...', 'Conferma il codice 1A2B-3C4D nel browser'] }, { label: 'Ho confermato nel browser', lines: ['✓ Authentication complete.', '- gh config set -h github.com git_protocol https', '✓ Configured git protocol', '✓ Logged in as ' + USER] }], apply: () => { S.env.gh = true; } },
  claudeinstall: { shell: 'ps', cmd: 'irm https://claude.ai/install.ps1 | iex', lines: ['Download di Claude Code...', 'Installazione in %USERPROFILE%\\.local\\bin', 'claude.exe installato'], apply: () => { S.env.claudeInstalled = true; } },
  claudelogin: { shell: 'cmd', cmd: '"' + P_CLAUDE + '"', lines: ['Welcome to Claude Code!', 'Select login method:', '  1. Claude account with subscription', '  2. Anthropic Console account (API usage billing)'],
    inter: [{ label: 'Scegli 1 e conferma nel browser', lines: ['Apertura del browser per il login...', '✓ Login successful.'] }], apply: () => { S.env.claudeLogin = true; }, immediate: true },
};
function prqCompute() {
  const e = S.env, ch = resolveChain(), ghOk = e.ghInstalled, G1 = 'Obbligatori', G2 = 'Opzionali', G3 = 'Provider AI (ne basta uno)';
  const akey = S.settings.anthropicapikey.trim() ? 'Tools > Options' : e.anthropicKey ? 'variabile ANTHROPIC_API_KEY' : null;
  const items = [
    { id: 'svn', g: G1, title: 'Client Subversion (svn.exe)', ok: e.svn, detail: e.svn ? P_SVN : 'svn.exe non trovato: serve per tutte le operazioni SVN.',
      instr: 'Si apre una finestra con:  winget install --id Slik.Subversion -e\nOppure installa TortoiseSVN e, nell\'installer, abilita "command line client tools".\nPoi premi Ricontrolla (se svn non viene trovato, riavvia Visual Studio).', p1: 'Installa con winget', p2: 'Pagina download' },
    { id: 'tortoisesvn', g: G2, title: 'TortoiseSVN (diff nativo)', ok: e.tortoise, detail: e.tortoise ? P_TSVN : 'Opzionale: senza, il diff si vede nel pannello inline.',
      instr: 'Scarica TortoiseSVN da https://tortoisesvn.net/downloads.html\nNell\'installer abilita anche "command line client tools".', p1: 'Pagina download' },
    { id: 'gh-cli', g: G3, title: 'GitHub CLI (gh)', ok: ghOk, detail: ghOk ? P_GH : 'gh.exe non trovato (per Copilot e GitHub Models).',
      instr: 'Si apre una finestra con:  winget install --id GitHub.cli -e\nPoi premi Ricontrolla. Se gh non viene trovato, riavvia Visual Studio (il PATH non si aggiorna da solo).', p1: ghOk ? null : 'Installa GitHub CLI' },
    { id: 'gh-login', g: G3, title: 'GitHub CLI: login', ok: ghOk && e.gh, detail: !ghOk ? 'Installa prima GitHub CLI.' : e.gh ? 'login effettuato' : 'non hai ancora fatto login.',
      instr: 'Si apre una finestra con:  gh auth login --hostname github.com --git-protocol https --web\nConferma il codice nel browser, poi premi Ricontrolla.', p1: ghOk && !e.gh ? 'Accedi a GitHub' : null },
    { id: 'claude-code', g: G3, title: 'Claude Code', ok: e.claudeInstalled, detail: !e.claudeInstalled ? 'claude.exe non trovato.' : `${P_CLAUDE} (il login non è verificabile: premi "Accedi a Claude Code" se non l'hai mai fatto)`,
      instr: 'Si apre una finestra PowerShell con:  irm https://claude.ai/install.ps1 | iex\nPoi premi Ricontrolla ed esegui "Accedi a Claude Code" (nella finestra che si apre, /login con il tuo abbonamento).', p1: e.claudeInstalled ? 'Accedi a Claude Code' : 'Installa Claude Code', p2: e.claudeInstalled ? null : 'Pagina documentazione' },
    { id: 'anthropic-key', g: G3, title: 'Anthropic API Key', ok: !!akey, detail: akey ? `chiave disponibile (${akey})` : 'nessuna chiave',
      instr: 'Incolla la chiave in Tools > Options > SVNAssist > Anthropic API Key,\noppure imposta la variabile d\'ambiente ANTHROPIC_API_KEY e riavvia Visual Studio.' },
    { id: 'copilot-runtime', g: G3, title: 'Runtime GitHub Copilot (~100 MB)', ok: e.copilotRuntime, detail: e.copilotRuntime ? 'scaricato' : 'si scarica da solo al primo uso con AI Provider = copilot.',
      instr: 'Premi "Scarica ora" oppure imposta AI Provider = copilot in Tools > Options > SVNAssist.\nRichiede anche il login a GitHub (gh auth login).', p1: e.copilotRuntime ? null : 'Scarica ora (~100 MB)' },
  ];
  const provider = (S.settings.aiprovider || '').trim().toLowerCase() || 'auto', usable = ch.chain.map(c => c.name);
  const problems = (e.svn ? 0 : 1) + (usable.length ? 0 : 1);
  return { items, provider, usable, svnMissing: !e.svn, summary: problems === 0 ? 'Prerequisiti ✓' : `Prerequisiti (${problems} da sistemare)`,
    ai: usable.length ? `AI Provider: ${provider}. Utilizzabili: ${usable.join(' → ')}` : `AI Provider: ${provider}. Nessun provider AI utilizzabile: configurane almeno uno.` };
}
const prqSnap = () => S.prq.snap || (S.prq.snap = prqCompute());
function prqRefresh() { S.prq.snap = prqCompute(); }
function prqInit() { if (S.prq.init) return; S.prq.init = true; prqRefresh(); if (S.prq.snap.svnMissing) S.ui.prereq = true; }   // si apre da sola se manca svn
const openUrl = url => toast('Apertura nel browser: ' + url, 3500);
// finestra console simulata: comando esatto; l'effetto si vede solo con "Ricontrolla"
async function consoleRun(key) {
  const p = CONSOLES[key], prompt_ = p.shell === 'ps' ? 'PS C:\\Users\\' + USER + '>' : 'C:\\Users\\' + USER + '>';
  let box, finished = false;
  const done = modal({
    title: (p.shell === 'ps' ? 'Windows PowerShell' : 'Prompt dei comandi'), cancel: true, banner: L('Finestra esterna simulata (la vera estensione apre cmd.exe / powershell.exe)', 'Simulated external window (the real extension opens cmd.exe / powershell.exe)'),
    body: `<pre id="cs" style="margin:0;background:#0c0c0c;border:1px solid var(--bd);padding:8px;min-height:170px;font:11.5px/1.5 var(--mono);white-space:pre-wrap;word-break:break-all"></pre><div id="cst" style="margin-top:8px"></div>`,
    buttons: [{ label: 'Chiudi finestra', value: true, primary: true, disabled: true }], onOpen: el => { box = el; },
  });
  await sleep(80);
  const pre = box.querySelector('#cs'), live = () => box.isConnected;
  pre.textContent = prompt_ + ' ' + p.cmd + '\n'; logCmd('[console] ' + p.cmd); await sleep(500);
  const stream = async ls => { for (const l of ls) { if (!live()) return; pre.textContent += TR(l) + '\n'; await sleep(450); } };
  if (p.wg && !S.env.winget) { await stream(["'winget' non è riconosciuto come comando interno o esterno,", 'un programma eseguibile o un file batch.']); }
  else {
    await stream(p.lines);
    for (const st of (p.inter || [])) {
      if (!live()) return;
      const holder = box.querySelector('#cst'); holder.innerHTML = `<button class="btn primary" id="cstep">${esc(TR(st.label))}</button>`;
      await new Promise(r => { const b = holder.querySelector('#cstep'); b.focus(); b.onclick = r; });
      holder.innerHTML = ''; await stream(st.lines);
    }
    if (!live()) return;
    finished = true;
  }
  pre.textContent += '\n' + prompt_ + ' _\n';
  const b = box.querySelector('[data-m="0"]'); b.disabled = false; b.focus();
  await done;
  if (finished) { if (p.immediate) p.apply(); else S.pending[key] = true; }
  render();
}
function prqLaunch(key, msg) { S.prq.feedback = msg; render(); return consoleRun(key); }
async function prqRun(arg) {
  const [id, w] = arg.split('|'), primary = w === '1', it = prqSnap().items.find(x => x.id === id), P = S.prq;
  if (P.busy || !it) return; P.busy = true;
  try {
    if (id === 'svn') { if (primary) await prqLaunch('svn', "Si è aperta una finestra con l'installazione di SVN: al termine premi Ricontrolla."); else openUrl('https://sliksvn.com/download/'); }
    else if (id === 'tortoisesvn') openUrl('https://tortoisesvn.net/downloads.html');
    else if (id === 'gh-cli') await prqLaunch('ghcli', "Si è aperta una finestra con l'installazione di GitHub CLI: al termine premi Ricontrolla (se gh non viene trovato, riavvia VS).");
    else if (id === 'gh-login') await prqLaunch('ghlogin', 'Si è aperta una finestra: conferma il codice nel browser, poi premi Ricontrolla.');
    else if (id === 'claude-code') {
      if (primary && it.p1.startsWith('Accedi')) await prqLaunch('claudelogin', 'Si è aperta una finestra con Claude Code: se richiesto esegui /login, poi premi Ricontrolla.');
      else if (primary) await prqLaunch('claudeinstall', "Si è aperta una finestra PowerShell con l'installazione di Claude Code: al termine premi Ricontrolla.");
      else openUrl('https://docs.claude.com/en/docs/claude-code/overview');
    } else if (id === 'copilot-runtime') {
      P.feedback = 'Download del runtime Copilot in corso (~100 MB)...'; render();
      let box; const done = modal({ title: 'Runtime GitHub Copilot', body: '<div class="dl"><div class="pbar"><i id="cb"></i></div><div id="ct">Avvio...</div></div>', buttons: [{ label: 'Chiudi', value: true, primary: true, disabled: true }], onOpen: el => { box = el; } });
      await sleep(80);
      await downloadCopilot(d => { if (d) { box.querySelector('#cb').style.width = d.pct + '%'; box.querySelector('#ct').textContent = d.label; } });
      const b = box.querySelector('[data-m="0"]'); b.disabled = false; b.focus(); await done;
      P.feedback = 'Runtime Copilot scaricato.'; prqRefresh();
    }
  } catch (e) { P.feedback = 'Errore: ' + e.message; } finally { P.busy = false; }
  render();
}
async function prqRecheck() {
  const was = prqSnap().svnMissing;
  Object.keys(S.pending).forEach(k => CONSOLES[k].apply()); S.pending = {};
  prqRefresh();
  if (was && !S.prq.snap.svnMissing) { if (S.vm.wcPath) await vmRefresh(undefined, true); else await autoDetect(); }
  render();
}
function prereqOpen() { S.ui.statusOpen = true; S.ui.prereq = true; S.ui.view = 'dock'; prqInit(); render(); const d = $('.prq'); if (d) d.scrollIntoView({ block: 'nearest' }); }

// ---------- procedura guidata (specchio di WizardStore del backend) ----------
const WIZ_PROV = [
  { id: 'copilot', title: 'GitHub Copilot', cost: 'GitHub Copilot: serve un abbonamento Copilot (le richieste possono consumare "premium request"), GitHub CLI con login (gh auth login) e il runtime Copilot (~100 MB, scaricato al primo uso).' },
  { id: 'claudecode', title: 'Claude Code (abbonamento Claude)', cost: 'Claude Code: serve Claude Code installato e il login (/login) con un abbonamento Claude Pro/Max; usa la quota del tuo abbonamento.' },
  { id: 'claude', title: 'Claude API (API key, a consumo)', cost: 'Claude API: serve una API key Anthropic; l\'uso è a pagamento a consumo (Haiku costa meno di Sonnet, Sonnet meno di Opus).' },
  { id: 'openai', title: 'GitHub Models / OpenAI-compatibile', cost: 'OpenAI-compatibile: con GitHub Models (default) basta il login GitHub (gh auth login) o un token, gratis entro i limiti; con altri endpoint serve la loro API key (a pagamento, tranne Ollama in locale).' },
];
// Elenchi FINTI della demo (id e costi inventati: nell'app vengono dal provider; nessun modello e' "consigliato", sceglie l'utente).
const WIZ_MODELS = {
  claude: [['claude-sonnet-5-5', 'Claude Sonnet 5.5', ''], ['claude-haiku-5-5', 'Claude Haiku 5.5', ''], ['claude-opus-5-5', 'Claude Opus 5.5', '']],
  copilot: [['default', 'Predefinito di Copilot (lo sceglie Copilot per il tuo account)', ''], ['demo-modello-a', 'Modello demo A', '1× richieste premium per richiesta'],
    ['demo-modello-b', 'Modello demo B', '0× richieste premium per richiesta'], ['demo-modello-c', 'Modello demo C (costo non dichiarato)', '']],
  openai: [['openai/gpt-4o-mini', 'GPT-4o mini', ''], ['openai/gpt-4o', 'GPT-4o', ''], ['openai/gpt-4.1-mini', 'GPT-4.1 mini', ''], ['openai/gpt-4.1', 'GPT-4.1', '']],
};
WIZ_MODELS.claudecode = WIZ_MODELS.claude;
const WIZ_MODEL_KEY = { copilot: 'copilotmodel', claude: 'claudemodel', claudecode: 'claudemodel', openai: 'aimodel' };
const WIZ_INSTALL = { copilot: ['gh-cli', 'copilot-runtime'], claudecode: ['claude-code'], claude: [], openai: [] };
const freshWiz = () => ({ open: false, mode: 'ai', step: 1, from: false, provider: '', busy: false, model: '', upd: '', refreshes: 0 });
const wizModels = W => { const l = WIZ_MODELS[W.provider] || []; return W.provider === 'copilot' && W.refreshes % 2 === 1 ? l.filter(m => m[0] !== 'demo-modello-c') : l; };   // ogni 2 aggiornamenti un modello "sparisce", come con Copilot
const wizItem = i => ({ id: i.id, group: i.g, title: i.title, ok: !!i.ok, detail: i.detail, instructions: i.ok ? '' : (i.instr || ''), primary: i.ok ? '' : (i.p1 || ''), secondary: i.ok ? '' : (i.p2 || '') });
function wizCompute() {
  const W = S.wiz, P = prqCompute(), byId = id => P.items.find(i => i.id === id), e = S.env;
  if (W.mode === 'prereq') {
    const ai = P.usable.length > 0, items = [wizItem(byId('svn')), { id: 'ai', group: 'Provider AI', title: 'Provider AI per i commit message', ok: ai, detail: ai ? P.usable.join(' → ') : 'Nessun provider AI utilizzabile: serve per generare i messaggi di commit.', instructions: ai ? '' : 'La procedura guidata ti accompagna nella scelta e nell\'accesso.', primary: ai ? '' : 'Configura l\'AI', secondary: '' }];
    return { items, auth: '', authOk: false, authDetail: '', canNext: items.every(i => i.ok) };
  }
  const items = W.step === 2 ? (WIZ_INSTALL[W.provider] || []).map(id => wizItem(byId(id))) : [];
  const all = (WIZ_INSTALL[W.provider] || []).map(id => byId(id).ok);
  const ghModels = isGhModels(S.settings.aiendpoint);
  const authOk = { copilot: byId('gh-login').ok, claude: byId('anthropic-key').ok, openai: !!S.settings.aiapikey.trim() || (ghModels && e.gh), claudecode: false }[W.provider] || false;
  const authDetail = W.provider === 'claudecode' ? 'Il login a Claude Code non si può verificare da qui: se non l\'hai mai fatto, aprilo e digita /login.'
    : W.provider === 'copilot' ? byId('gh-login').detail : W.provider === 'claude' ? byId('anthropic-key').detail : (S.settings.aiapikey.trim() ? 'chiave in Tools > Options' : authOk ? 'token GitHub rilevato (GitHub Models)' : 'nessuna chiave né token GitHub.');
  const canNext = !W.busy && ({ 1: !!W.provider, 2: all.every(Boolean), 3: authOk || W.provider === 'claudecode', 4: !!W.model }[W.step]);
  return { items, auth: { copilot: 'github', claudecode: 'claudecode', claude: 'key', openai: 'openai' }[W.provider] || '', authOk, authDetail, canNext };
}
function wizardSnap() {
  const W = S.wiz, c = W.open ? wizCompute() : { items: [], auth: '', authOk: false, authDetail: '', canNext: false };
  return { open: W.open, mode: W.mode, step: W.step, fromGenerate: W.from, provider: W.provider, busy: W.busy, feedback: W.open ? (S.prq.feedback || '') : '',
    providers: WIZ_PROV.map(p => ({ ...p })), items: c.items, auth: c.auth, authOk: c.authOk, authDetail: c.authDetail, endpoint: S.settings.aiendpoint,
    models: W.step === 4 && W.mode === 'ai' ? wizModels(W).map(([value, label, cost]) => ({ value, label, cost })) : [], model: W.model, canNext: !!c.canNext,
    modelsLoading: false, modelsUpdated: W.step === 4 ? W.upd : '', modelsNote: '', modelsError: false, modelsSource: W.step === 4 && W.upd ? 'live' : '',
    modelsAccount: W.step === 4 && W.provider === 'copilot' ? 'Account GitHub: demo-utente (accesso: gh-cli)' : '', modelSaved: W.step === 4 ? (S.settings[WIZ_MODEL_KEY[W.provider]] || (W.provider === 'copilot' ? 'default' : '')) : '' };
}
function wizOpen(from) { const p = (S.settings.aiprovider || '').toLowerCase(); S.wiz = Object.assign(freshWiz(), { open: true, from: !!from, provider: WIZ_INSTALL[p] ? p : '' }); S.prq.feedback = ''; render(); }
function wizOpenPrereq() { S.wiz = Object.assign(freshWiz(), { open: true, mode: 'prereq' }); S.prq.feedback = ''; render(); }
function wizApplyPending() { Object.keys(S.pending).forEach(k => CONSOLES[k].apply()); S.pending = {}; prqRefresh(); }
const WIZ = {
  wizardOpen: () => wizOpen(false), wizardOpenPrereq: () => wizOpenPrereq(),
  wizardCancel: () => { S.wiz.open = false; render(); },
  wizardPick: a => { if (!WIZ_INSTALL[a.provider]) throw new Error('Provider sconosciuto: ' + a.provider); if (S.wiz.step === 1) S.wiz.provider = a.provider; render(); },
  wizardBack: () => { if (S.wiz.step > 1) S.wiz.step--; render(); },
  wizardNext: () => {
    const W = S.wiz; if (W.step === 2 || W.step === 3) wizApplyPending();
    if (!wizCompute().canNext || W.step >= 4) return render();
    W.step++; if (W.step === 4) { W.model = WIZ_MODELS[W.provider][0][0]; W.upd = new Date().toISOString(); W.refreshes = 0; } render();
  },
  wizardRecheck: () => { wizApplyPending(); render(); },
  wizardModelsRefresh: () => { const W = S.wiz; if (W.step !== 4) return; W.refreshes++; W.upd = new Date().toISOString(); if (!wizModels(W).some(m => m[0] === W.model)) W.model = wizModels(W)[0][0]; render(); },
  wizardOpenModels: () => { const p = (S.settings.aiprovider || '').toLowerCase(); wizOpen(true); const W = S.wiz; W.provider = WIZ_INSTALL[p] ? p : 'copilot'; W.step = 4; W.model = wizModels(W)[0][0]; W.upd = new Date().toISOString(); render(); },
  wizardOpenAuth: () => { const p = (S.settings.aiprovider || '').toLowerCase(); wizOpen(true); const W = S.wiz; W.provider = WIZ_INSTALL[p] ? p : 'copilot'; W.step = 3; render(); },
  wizardRun: async a => {
    const W = S.wiz, it = wizCompute().items.find(x => x.id === a.id); if (!it || W.busy) return;
    if (a.id === 'ai') { wizOpen(false); return; }
    W.busy = true; render();
    try { await prqRun(a.id + '|' + (a.primary ? 1 : 2)); wizApplyPending(); } finally { W.busy = false; render(); }
  },
  wizardLogin: async () => {
    const W = S.wiz; W.busy = true; render();
    try {
      if (W.provider === 'claudecode') await prqLaunch('claudelogin', 'Si è aperto un terminale con Claude Code: se richiesto esegui /login, poi torna qui.');
      else if (S.env.ghInstalled) await prqLaunch('ghlogin', 'Si è aperto un terminale: conferma il codice nel browser, poi torna qui.');
      else await prqLaunch('ghcli', 'Si è aperto un terminale con l\'installazione di GitHub CLI: al termine premi di nuovo Accedi (se gh non viene trovato, riavvia VS).');
    } finally { W.busy = false; render(); }
  },
  wizardSetAuth: a => {
    const W = S.wiz, ep = String(a.endpoint || '').trim(), key = String(a.key || '').trim();
    if (W.provider === 'openai' && ep) {
      let ok = false; try { const u = new URL(ep); ok = u.protocol === 'https:' || (u.protocol === 'http:' && ['localhost', '127.0.0.1', '[::1]'].includes(u.hostname)); } catch (e) { ok = false; }
      if (!ok) throw new Error('L\'endpoint deve essere un URL https (o http://localhost).');
      S.settings.aiendpoint = ep;
    }
    if (key && W.provider === 'claude') S.settings.anthropicapikey = key;
    if (key && W.provider === 'openai') S.settings.aiapikey = key;
    prqRefresh(); render();
  },
  wizardFinish: async a => {
    const W = S.wiz; if (W.step !== 4) throw new Error('La procedura non è arrivata al passo del modello.');
    if (!/^[A-Za-z0-9][A-Za-z0-9._:\/@+-]{0,199}$/.test(String(a.model || '').trim())) throw new Error('Modello non valido: ' + a.model);   // qualsiasi id valido, anche da "Altro..."
    S.settings.aiprovider = W.provider; S.settings[WIZ_MODEL_KEY[W.provider]] = String(a.model).trim(); S.f.optionsSaved = true;
    const from = W.from; W.open = false; prqRefresh(); render();
    if (from) await vmAi('gen');
  },
  openOptions: () => { S.wiz.open = false; render(); return optionsDlg(); },
};

// =====================================================================
//  ELENCO FILE STILE "GIT CHANGES" (come ChangeRowFactory / ChangesTreeBuilder)
//  Lista APPIATTITA di righe (sezione / cartella / file), non un TreeView annidato.
// =====================================================================
const SEC_NAMES = { staged: 'Staged', changes: 'Modifiche', unversioned: 'Non versionati' };
const STNAME = { M: 'Modificato', A: 'Aggiunto', D: 'Eliminato', C: 'Conflitto', '?': 'Non versionato', '!': 'Mancante', R: 'Sostituito', N: 'Normale' };
const secOf = f => f.sel ? 'staged' : f.st === '?' ? 'unversioned' : 'changes';   // sel = "staged"
const secItems = sec => S.vm.files.filter(f => secOf(f) === sec);
const under = (items, key) => key ? items.filter(f => f.path === key || f.path.startsWith(key + '\\')) : items;
const byLabel = (a, b) => a.label.localeCompare(b.label, 'it', { sensitivity: 'base' });
const fname = f => base(f.path) + (f.dir ? '\\' : '');
function buildTree(items) {
  const root = { label: '', path: '', dirs: [], files: [] };
  for (const it of items) {
    const segs = it.path.split('\\'); let n = root;
    for (let i = 0; i < segs.length - 1; i++) {
      let d = n.dirs.find(x => x.label.toLowerCase() === segs[i].toLowerCase());
      if (!d) { d = { label: segs[i], path: n.path ? n.path + '\\' + segs[i] : segs[i], dirs: [], files: [] }; n.dirs.push(d); }
      n = d;
    }
    n.files.push(it);
  }
  return root;
}
function compactNode(d) { let cur = d, label = d.label; while (cur.files.length === 0 && cur.dirs.length === 1) { cur = cur.dirs[0]; label += '\\' + cur.label; } return { cur, label }; }
// risolve la chiave di riga del protocollo (docs/ui-protocol.md): file | folder | section
function getRow(key) {
  if (Array.isArray(key)) { const rs = key.map(getRow); return rs.length === 1 ? rs[0] : { kind: 'multi', section: rs[0].section, key: '', entries: [...new Set(rs.flatMap(r => r.entries))] }; }   // selezione multipla
  const i = key.indexOf(':'), sec = key.slice(0, i), p = key.slice(i + 1).replace(/\//g, '\\');
  if (sec === 'section') return { kind: 'section', section: p, key: '', entries: secItems(p), name: SEC_NAMES[p] };
  const all = secItems(sec), f = all.find(x => x.path === p);
  if (f) return { kind: 'file', entries: [f], file: f, section: sec };
  return { kind: 'folder', section: sec, key: p, entries: under(all, p), name: p };
}
const confirmBox = text => modal({ title: 'SVNAssist', icon: '&#10067;', cancel: false, body: `<p>${esc(TR(text))}</p>`, buttons: [{ label: 'OK', value: true, primary: true }, { label: 'Annulla', value: false }] });
const listForConfirm = es => es.slice(0, 8).map(e => `• ${e.path} (${TR(STNAME[e.st])})`).join('\n') + (es.length > 8 ? `\n… ${L('e altri', 'and')} ${es.length - 8}${L('', ' more')}` : '');
const IS_REV = ['M', 'A', 'D', 'C', '!', 'R'];
async function rowOp(op0, key) {
  const op = { add: 'add', deleteFile: 'del', revert: 'rev', resolve: 'res', ignore: 'ign', lock: 'lock', unlock: 'unlock' }[op0];
  const vm = S.vm, row = getRow(key); if (!row || !op) return;
  const done = async msg => { await vmRefresh(msg); };
  try {
    if (op === 'add') {
      const aff = row.entries.filter(f => f.st === '?');
      if (!aff.length) { setStatus('Nessun elemento non versionato da aggiungere.'); return render(); }
      setStatus('Aggiunta a SVN in corso...'); render();
      await svn(`add --force ${row.kind === 'folder' && row.section === 'unversioned' ? '"' + fwd(row.key) + '"' : '--targets (' + aff.length + ' elementi)'}`, 500);
      aff.forEach(f => svnAdd(f.path)); aff.forEach(f => { f.sel = true; });
      await done(`Aggiunti a SVN: ${aff.length} elementi.`);
    } else if (op === 'del' && row.kind !== 'file') {   // Canc su una cartella: elementi sotto la riga, versionati svn delete, non versionati dal disco
      const its = row.entries.filter(f => f.st !== 'D'), vers = its.filter(f => f.st !== '?'), loose = its.filter(f => f.st === '?');
      if (!its.length) { setStatus("Nessun file idoneo per l'eliminazione."); return render(); }
      let msg = `Eliminare ${its.length} elementi?\n\n${listForConfirm(its)}\n\nI versionati (${vers.length}) verranno rimossi da SVN al prossimo commit; i non versionati (${loose.length}) andranno nel cestino, cartelle comprese.`;
      if (its.some(f => ['M', 'R', 'C', 'A'].includes(f.st))) msg += '\n\nATTENZIONE: il file ha modifiche locali non committate, che andranno perse.';
      if (!await confirmBox(msg)) return;
      setStatus('Eliminazione in corso...'); render();
      if (vers.length) { await svn(`delete --force --targets (${vers.length} elementi)`, 500); vers.forEach(f => { if (fileBy(f.path)) svnDelete(f.path); }); }
      if (loose.length) { await svn(`(rimozione dal disco) ${loose.length} elementi`, 300); S.files = S.files.filter(x => !loose.includes(x)); }
      await done(`Eliminati ${its.length} elementi.`);
    } else if (op === 'del') {   // Canc su un file: elimina dal filesystem (con conferma) come Git Changes
      const f = row.file; if (!f || f.dir) { setStatus('Seleziona un file da eliminare.'); return render(); }
      let msg = f.st === '?' ? `Eliminare "${f.path}" dal disco?\n\nIl file non è versionato: l'operazione non è annullabile.` : `Eliminare "${f.path}"?\n\nIl file verrà eliminato dalla cartella di lavoro e rimosso da SVN al prossimo commit.`;
      const force = ['M', 'R', 'C', 'A'].includes(f.st);
      if (force) msg += '\n\nATTENZIONE: il file ha modifiche locali non committate, che andranno perse.';
      if (!await confirmBox(msg)) return;
      setStatus('Eliminazione in corso...'); render();
      if (f.st === '?') { await svn(`(rimozione dal disco) "${fwd(f.path)}"`, 300); S.files = S.files.filter(x => x.path !== f.path); }
      else if (f.st === '!') { await svn(`delete "${fwd(f.path)}"`, 400); svnDelete(f.path); }
      else { await svn(force ? `delete --force "${fwd(f.path)}"` : `delete "${fwd(f.path)}"`, 500); svnDelete(f.path); }
      await done(`Eliminato: ${f.path}.`);
    } else if (op === 'lock') {
      const f = row.file; if (!f || f.dir || f.locked || f.st !== 'M') { setStatus('Seleziona un file modificato non ancora bloccato.'); return render(); }
      setStatus('Lock in corso...'); render();
      await svn(`lock "${fwd(f.path)}"`, 400); LOCKS.add(f.path);
      await done(`Bloccato (lock): ${f.path}`);
    } else if (op === 'unlock') {
      const f = row.file; if (!f || !f.locked) { setStatus('Seleziona un file bloccato da te.'); return render(); }
      setStatus('Unlock in corso...'); render();
      await svn(`unlock "${fwd(f.path)}"`, 400); LOCKS.delete(f.path);
      await done(`Sbloccato (unlock) completato: ${f.path}`);
    } else if (op === 'rev') {
      const t = row.entries.filter(f => IS_REV.includes(f.st));
      if (!t.length) { setStatus('Nessun elemento idoneo per SVN Revert.'); return render(); }
      const scope = row.kind === 'multi' ? '' : row.kind === 'folder' ? ` nella cartella "${row.key}"` : row.kind === 'section' ? ` (${SEC_NAMES[row.section]})` : '';
      if (!await confirmBox(`Annullare le modifiche locali su ${t.length} elementi${scope}?\n\n${listForConfirm(t)}\n\nLe modifiche andranno perse e l'operazione non è annullabile.`)) return;
      setStatus('Revert in corso...'); render();
      await svn(`revert --depth infinity --targets (${t.length} elementi)`, 500); t.forEach(f => svnRevert(f.path));
      await done(`Revert completato su ${t.length} elementi.`);
    } else if (op === 'res') {
      const f = row.file; if (!f || f.st !== 'C') { setStatus('Seleziona un file in conflitto da risolvere.'); return render(); }
      const pick = await modal({
        title: 'SVNAssist', icon: '&#10067;', cancel: null,
        body: `<p>${L('Come vuoi risolvere il conflitto su', 'How do you want to resolve the conflict on')} "${esc(base(f.path))}"?\n\n${L('• Ho risolto a mano: tieni il file com\'è, già sistemato\n• Tieni il mio file: scarta le modifiche del server\n• Prendi quello del server: scarta le TUE modifiche locali\n• Torna alla base: scarta le modifiche di entrambi', '• I resolved it by hand: keep the file as it is, already fixed\n• Keep my file: discard the changes from the server\n• Take the one from the server: discard YOUR local changes\n• Back to the base: discard both changes')}</p>`,
        buttons: [{ label: 'Ho risolto a mano', value: 'working', primary: true }, { label: 'Tieni il mio file', value: 'mine-full' }, { label: 'Prendi quello del server', value: 'theirs-full' }, { label: 'Torna alla base', value: 'base' }, { label: 'Annulla', value: null }],
      });
      if (!pick) return;
      setStatus('Risoluzione conflitto in corso...'); render();
      await svn(`resolve --accept ${pick} "${fwd(f.path)}"`, 400); svnResolve(f.path, pick);
      await done(`Conflitto risolto: ${f.path}`);
    } else if (op === 'ign') {
      const t = row.entries.filter(f => f.st === '?');
      if (!t.length) { setStatus('Add to Ignore List è disponibile solo per elementi non versionati.'); return render(); }
      if (row.kind !== 'file' && !await confirmBox(`Aggiungere ${t.length} elementi non versionati alla ignore list (svn:ignore) delle rispettive cartelle?\n\n${listForConfirm(t)}`)) return;
      setStatus('Aggiornamento ignore list in corso...'); render();
      await svn('propset svn:ignore', 400); t.forEach(f => { if (fileBy(f.path)) svnIgnore(f.path); });
      await done(`Aggiunti alla ignore list: ${t.length} elementi.`);
    }
  } catch (e) {
    const lab = { add: 'add', del: 'delete', rev: 'revert', res: 'resolve', ign: 'ignore list' }[op];
    setStatus(`Errore ${lab}: ${e.message}`); render();
  }
}

// =====================================================================
//  MENU "SVN" nel tasto destro di Esplora soluzioni (SolutionExplorerMenu / SvnContextCommands)
//  I comandi rispondono con message box (ShowPromptAsync), come la vera estensione.
// =====================================================================
const wcUnder = path => S.files.filter(f => !path || f.path === path || f.path.startsWith(path + '\\'));
const EN_ST = { M: 'Modified', A: 'Added', D: 'Deleted', C: 'Conflicted', '?': 'Unversioned', '!': 'Missing', R: 'Replaced' };
const CONTAINER_EXT = ['.sln', '.slnx', '.csproj', '.vbproj', '.fsproj', '.vcxproj', '.proj', '.shproj', '.wapproj'];
const showText = text => modal({ title: 'SVNAssist', wide: true, cancel: true, body: `<pre class="cmd" style="max-height:55vh;overflow:auto;white-space:pre">${esc(text)}</pre>` });
// equivalente di SvnTarget.Resolve: .sln/.csproj -> cartella che li contiene
function seTarget(type, path) {
  let p = path, isDir = true;
  if (type === 'file') { const m = path.match(/\.[^.\\]+$/); if (m && CONTAINER_EXT.includes(m[0].toLowerCase())) p = parentDir(path) === '.' ? '' : parentDir(path); else isDir = false; }
  const full = p ? WC + '\\' + p : WC, pd = parentDir(p);
  return { path: p, full, isDir, inWc: !!(S.solution && S.solution.inWc), workDir: isDir ? full : (pd === '.' || !p ? WC : WC + '\\' + pd), workRel: isDir ? p : (pd === '.' ? '' : pd) };
}
const ERR_TITLE = { update: "Errore durante l'update", commit: "Errore nell'apertura di SVN Changes", diff: 'Errore durante il diff', log: "Errore nell'apertura del log", add: "Errore durante l'add", revert: 'Errore durante il revert', ign: "Errore durante l'aggiunta alla ignore list" };
async function seOp(kind, arg) {
  const i = arg.indexOf('|'), type = arg.slice(0, i), path = arg.slice(i + 1);
  if (!(await ensureSvn()) && !S.env.svn) return;
  if (!S.solution) return;
  const t = seTarget(type, path);
  if (!t.inWc) { await prompt(`Non è una working copy SVN:\n${t.full}`); return; }
  let refresh = false;
  try {
    if (kind === 'update') {
      await svn(`update "${fwd(t.workRel || '.')}"`, 900); svnUpdate();
      const conf = S.files.filter(f => f.st === 'C').map(f => f.path);
      let summary = `Aggiornato alla revisione ${S.headRev}`;
      if (conf.length) summary += `\n\n${conf.length} elementi in conflitto:\n${conf.slice(0, 15).join('\n')}${conf.length > 15 ? `\n... e altri ${conf.length - 15}` : ''}`;
      await prompt(`${summary}\n\n${t.workDir}${t.isDir ? '' : '\n(aggiornata la cartella che contiene il file)'}`);
      refresh = true;
    } else if (kind === 'commit') {
      await openStatus();
    } else if (kind === 'diff') {
      if (!t.isDir && S.env.tortoise) { toast('Diff aperto in TortoiseSVN: ' + t.full); logCmd('TortoiseProc.exe /command:diff /path:"' + t.full + '"'); return; }
      await svn(`diff "${fwd(t.path || '.')}"`, 400);
      let diff = t.isDir ? wcUnder(t.path).filter(f => !f.dir && ['M', 'A', 'D', 'R', 'C'].includes(f.st)).map(f => fileDiffText(f.path)).join('\n') : fileDiffText(t.path);
      if (!diff.trim()) { await prompt(`Nessuna modifica rispetto a BASE:\n${t.full}`); return; }
      if (diff.length > 4000) diff = diff.slice(0, 4000) + '\n... (diff troncato: usa SVN Changes o TortoiseSVN per vederlo per intero)';
      await showText(diff);
    } else if (kind === 'log') {
      await openLog();
    } else if (kind === 'add') {
      const us = wcUnder(t.path).filter(f => f.st === '?');
      await svn(`add --force "${fwd(t.path || '.')}"`, 500);
      if (!us.length) throw new Error(`svn: warning: W150002: '${t.full}' is already under version control`);
      us.forEach(f => svnAdd(f.path));
      await prompt(`Aggiunto a SVN:\n${t.full}`); refresh = true;
    } else if (kind === 'revert') {
      let q;
      if (t.isDir) {
        const ch = wcUnder(t.path).filter(f => f.st !== 'N'), pd = propDirs().filter(d => !t.path || d === t.path || d.startsWith(t.path + '\\'));
        const names = ch.map(f => `${EN_ST[f.st]}  ${f.path}`).concat(pd.map(d => `Modified  ${d}`));
        if (!names.length) { await prompt(`Nessuna modifica da annullare in:\n${t.full}`); return; }
        q = `Annullare le modifiche locali di ${names.length} elementi in\n${t.full}\n\n${names.slice(0, 15).join('\n')}${names.length > 15 ? `\n... e altri ${names.length - 15}` : ''}`;
      } else q = `Annullare le modifiche locali di:\n${t.full}`;
      if (!await confirmBox(q + '\n\nL\'operazione non è reversibile.')) return;
      await svn(`revert --depth infinity "${fwd(t.path || '.')}"`, 500);
      wcUnder(t.path).filter(f => ['M', 'A', 'D', 'C', '!', 'R'].includes(f.st)).forEach(f => svnRevert(f.path));
      propDirs().filter(d => !t.path || d === t.path || d.startsWith(t.path + '\\')).forEach(d => svnRevert(d));
      await prompt(`Revert completato:\n${t.full}`); refresh = true;
    } else if (kind === 'ign') {
      if (!t.path) throw new Error("svn: E155007: la radice della working copy non si può ignorare (serve la cartella padre)");
      await svn('propset svn:ignore', 400); svnIgnore(t.path);
      await prompt(`Aggiunto a svn:ignore:\n${t.full}\n\nLa modifica alla proprietà va committata sulla cartella padre.`); refresh = true;
    }
  } catch (e) { await prompt(`${ERR_TITLE[kind]}:\n${e.message}`); }
  render(); if (refresh && S.ui.statusOpen && S.vm.wcPath) await vmRefresh(undefined, true);
}

// =====================================================================
//  DIALOGHI E FLUSSI
// =====================================================================
async function vsixFlow() {
  if (S.vsInstalled) return toast('SVNAssist è già installato');
  const go = await modal({
    title: 'VSIX Installer', body: `<div class="vsix"><div class="row"><div class="logo">SVN</div><div><b>SVNAssist</b><div class="muted">Estensione per Visual Studio 2026 · Subversion + commit message con AI</div></div></div>
      <table style="margin-top:12px;font-size:12.5px;border-collapse:collapse"><tr><td class="muted" style="padding:2px 14px 2px 0">Editore</td><td>Andrea Pinelli</td></tr><tr><td class="muted" style="padding:2px 14px 2px 0">Versione</td><td>0.2.0</td></tr><tr><td class="muted" style="padding:2px 14px 2px 0">Firma digitale</td><td>nessuna</td></tr></table>
      <p class="small muted" style="margin-top:12px">Prodotti di destinazione: Visual Studio Community / Professional / Enterprise 2026. Estensione non firmata: Windows può mostrare un avviso. Dopo l'installazione sarà necessario riavviare Visual Studio.</p></div>`,
    buttons: [{ label: 'Installa', value: true, primary: true }, { label: 'Annulla', value: false }], cancel: false,
  });
  if (!go) return;
  let box; const p = modal({ title: 'VSIX Installer', body: '<div class="vsix"><p id="vx">Installazione in corso...</p><div class="pbar"><i id="vb" style="width:0"></i></div></div>', buttons: [{ label: 'Chiudi', value: true, primary: true, disabled: true }], onOpen: el => box = el });
  await sleep(80);
  for (let i = 1; i <= 10; i++) { box.querySelector('#vb').style.width = i * 10 + '%'; await sleep(160); }
  box.querySelector('#vx').textContent = 'Installazione completata. Riavvia Visual Studio per usare SVNAssist.';
  const b = box.querySelector('[data-m="0"]'); b.textContent = 'Riavvia Visual Studio'; b.disabled = false; b.focus();
  await p;
  S.vsInstalled = true; restartVS();
}
async function restartVS() {
  S.restarting = true; render(); await sleep(1400); S.restarting = false;
  S.sess.svnPrompted = false; S.sess.aiPrompted = false;
  S.ui.statusOpen = false; S.ui.menu = null; S.vm = freshVM(); S.lvm = freshLVM(); S.mgDone = []; S.prq = { snap: null, feedback: '', init: false, busy: false }; S.watch.pending = false;
  render();
}
async function openSolDlg() {
  S.ui.menu = null;
  if (S.solution) return toast('Una soluzione è già aperta');
  const r = await modal({
    title: 'Apri progetto/soluzione', body: `<p class="muted small">Scegli una soluzione:</p>
      <label class="tg"><input type="radio" name="sol" value="a" checked><span><b>Acme.Shop.sln</b> <span class="tag ok">working copy SVN</span><span class="hint">${esc(WC)}</span></span></label>
      <label class="tg"><input type="radio" name="sol" value="b"><span><b>Appunti.sln</b> <span class="tag">non versionata</span><span class="hint">C:\\temp\\Appunti</span></span></label>`,
    buttons: [{ label: 'Apri', value: 'ok', primary: true, onClick: (el, close) => { close(el.querySelector('input:checked').value); return false; } }, { label: 'Annulla', value: null }], cancel: null,
  });
  if (!r) return;
  S.solution = r === 'a' ? { name: 'Acme.Shop', dir: WC, inWc: true } : { name: 'Appunti', dir: 'C:\\temp\\Appunti', inWc: false };
  render();
  if (S.ui.statusOpen) { toast('Cambio solution rilevato (polling ogni 5 s)'); await sleep(1200); await autoDetect(); }
}
async function closeSol() { S.ui.menu = null; S.solution = null; render(); if (S.ui.statusOpen) { await sleep(800); await autoDetect(); } }

const SETDEF = [
  ['aiprovider', 'AI Provider (auto / copilot / claudecode / claude / openai) - copilot scarica ~100 MB al primo uso'],
  ['claudemodel', 'Claude Model (Claude Code e Claude API: claude-sonnet-5-5 consigliato, claude-haiku-5-5, claude-opus-5-5)'],
  ['anthropicapikey', 'Anthropic API Key (provider Claude API; vuota = ANTHROPIC_API_KEY)'],
  ['copilotmodel', 'GitHub Copilot Model (vuoto = predefinito di Copilot)'],
  ['aiendpoint', 'AI Endpoint URL (provider openai; default: GitHub Models)'],
  ['aiapikey', 'AI API Key (provider openai: GitHub PAT per GitHub Models, oppure API key OpenAI)'],
  ['aimodel', 'AI Model (provider openai, es. openai/gpt-4o-mini)'],
  ['defaultlanguage', 'Default Language (auto / italiano / english)'],
  ['workingcopypath', 'Working Copy Path'],
];
const PROV_HINT = { auto: 'Ordine: Copilot (se runtime già scaricato) → Claude Code → Claude API → OpenAI-compatibile. Se uno fallisce si passa al successivo.', copilot: "Serve 'gh auth login'. Al primo uso scarica il runtime (~100 MB, verifica SHA-256).", claudecode: 'Serve Claude Code installato e con login (esegue "claude -p").', claude: 'Serve una Anthropic API Key (qui sotto) oppure la variabile ANTHROPIC_API_KEY.', openai: "Serve una AI API Key; per GitHub Models basta il token di 'gh auth login'." };
async function optionsDlg() {
  S.ui.menu = null;
  if (S.mode === 'guide') return prompt(L('Nella vera estensione qui si aprono le impostazioni: Tools > Options > SVNAssist.', 'In the real extension this opens the settings: Tools > Options > SVNAssist.'));
  const st = S.settings;
  const LBL = { aiprovider: 'Provider AI per i commit message', claudemodel: 'Modello Claude (solo Claude Code e Claude API)', anthropicapikey: 'API key Anthropic (solo Claude API; vuota = variabile ANTHROPIC_API_KEY)', copilotmodel: "Modello Copilot (solo Copilot). Serve un abbonamento Copilot e 'gh auth login'", aiendpoint: 'URL endpoint (solo OpenAI-compatibile; default GitHub Models)', aiapikey: 'API key o GitHub PAT (solo OpenAI-compatibile)', aimodel: 'Modello (solo OpenAI-compatibile / GitHub Models)', defaultlanguage: 'Lingua dei commit message', workingcopypath: 'Working Copy Path' };
  const PROVS = [['auto', 'Automatico (consigliato)'], ['copilot', 'GitHub Copilot (abbonamento)'], ['claudecode', 'Claude Code (abbonamento Claude)'], ['claude', 'Claude API (API key Anthropic)'], ['openai', 'OpenAI-compatibile / GitHub Models']];
  const LANGS = [['auto', 'Automatica'], ['italiano', 'Italiano'], ['english', 'English']];
  const opts = (list, cur) => list.map(([v, t]) => `<option value="${v}" ${String(cur).toLowerCase() === v ? 'selected' : ''}>${t}</option>`).join('');
  const rows = SETDEF.map(([k]) => `<div class="opt-row"><label for="opt-${k}">${esc(LBL[k])}</label>${k === 'aiprovider' ? `<select id="opt-${k}">${opts(PROVS, st[k])}</select>` : k === 'defaultlanguage' ? `<select id="opt-${k}">${opts(LANGS, st[k])}</select>` : `<input type="text" id="opt-${k}" value="${esc(st[k])}" autocomplete="off">`}</div>`).join('');
  const r = await modal({
    title: 'Opzioni', wide: true, cancel: false,
    body: `<div class="opt-grid"><div class="opt-tree"><div>&#9656; Ambiente</div><div>&#9656; Progetti e soluzioni</div><div>&#9656; Editor di testo</div><div class="on">&#9662; SVNAssist</div></div><div class="opt-form">${rows}<div class="small muted">Le chiavi inserite qui sono solo di prova: la demo non le invia a nessun servizio.</div></div></div>`,
    buttons: [{ label: 'OK', value: true, primary: true, onClick: el => { SETDEF.forEach(([k]) => { st[k] = el.querySelector('#opt-' + k).value; }); S.f.optionsSaved = true; prqRefresh(); } }, { label: 'Annulla', value: false }],
  });
  if (r) { toast('Impostazioni salvate'); render(); }
}

async function vmAi(kind, style) { if (S.vm.aiBusy) return; await aiCore(kind === 'improve' ? 'improve' : 'gen', vmAiUi(), style); }

// =====================================================================
//  AZIONI (event delegation)
// =====================================================================
function ctxMenu(x, y, items, append) {
  const h = $('#ctxhost');
  const html = `<div class="ctx${append ? ' subm' : ''}" role="menu" style="left:${Math.max(0, Math.min(x, innerWidth - 210))}px;top:${Math.max(0, Math.min(y, innerHeight - items.length * 28))}px;z-index:400">${items.map(i => i === '-' ? '<hr>' : `<button role="menuitem" ${i.off ? 'disabled' : ''} data-act="${i.act}" data-arg="${esc(i.arg || '')}" data-arg2="${esc(i.arg2 || '')}">${esc(i.label)}</button>`).join('')}</div>`;
  if (append) { h.querySelectorAll('.subm').forEach(e => e.remove()); h.insertAdjacentHTML('beforeend', html); } else h.innerHTML = html;
  const f = h.querySelector('.ctx:last-child button:not(:disabled)'); if (f) f.focus();
}
const closeCtx = () => { $('#ctxhost').innerHTML = ''; };
function runCmd(c) {
  S.ui.menu = null; S.ui.sub = false;
  if (c === 'status' || c === 'commit') return openStatus();
  if (c === 'log') return openLog();
  if (c === 'update') return menuUpdate();
}
async function menuUpdate() {
  render();
  if (!await ensureSvn()) return;
  if (!S.solution) return prompt('Nessuna solution aperta. Apri una solution in una working copy SVN.');
  try {
    if (!S.solution.inWc) { await prompt(`La solution non si trova in una working copy SVN:\n${S.solution.dir}`); return; }
    await svn('update', 900); const out = svnUpdate(); void out;
    const n = S.files.filter(f => f.st === 'C').length;
    await prompt(`Aggiornato alla revisione ${S.headRev}${n ? ` (${n} file in conflitto)` : ''}:\n${WC}`);
    if (S.ui.statusOpen && S.vm.wcPath) await vmRefresh(undefined, true);
  } catch (e) { await prompt(`Errore durante l'update:\n${e.message}`); }
  render();
}
// testi fissi della cornice (shell.html): data-it / data-en
function shellLang() {
  const l = __mockBridge.getLang();
  document.documentElement.lang = l; document.title = L('SVNAssist - Demo interattiva', 'SVNAssist - Interactive demo');
  $$('[data-en]').forEach(e => { const t = e.dataset[l]; if (e.textContent !== t) e.textContent = t; });
  $$('[data-act="lang"]').forEach(b => b.setAttribute('aria-pressed', b.dataset.arg === l));
}
const ACT = {
  togglePanel: () => { S.ui.panelOpen = !S.ui.panelOpen; render(); },
  reset: () => { startMode(S.mode); if (S.mode === 'guide') openStatus(); },
  lang: a => { __mockBridge.setLang(a); render(); },
  menu: a => { S.ui.menu = S.ui.menu === a ? null : a; S.ui.sub = false; if (!liveMenus().includes(a)) { S.ui.menu = null; toast(L('In questa demo funziona solo il menu Estensioni > SVNAssist', 'In this demo only the Extensions > SVNAssist menu works')); } render(); },
  subToggle: () => { S.ui.sub = !S.ui.sub; render(); },
  cmd: a => runCmd(a),
  vsixOpen: () => { S.ui.menu = null; render(); vsixFlow(); },
  openSolDlg: () => openSolDlg(), closeSol: () => closeSol(), optionsOpen: () => optionsDlg(),
  openFile: a => { if (!S.ui.open.includes(a)) S.ui.open.push(a); S.ui.active = a; S.ui.selFile = a; S.ui.view = 'doc'; S.ui.seOpen = false; render(); },
  nvSe: () => { S.ui.seOpen = !S.ui.seOpen; render(); }, nvView: a => { S.ui.view = a; S.ui.seOpen = false; render(); },
  prereqToggle: () => { S.ui.prereq = !S.ui.prereq; if (S.ui.prereq) prqRefresh(); render(); }, prereqOpen: () => prereqOpen(), prqRecheck: () => prqRecheck(), prqRun: a => prqRun(a),
  activate: a => { S.ui.active = a; render(); },
  mergeAccept: () => mrgClose(true),
  edRevert: () => { closeCtx(); return edRevert(); },
  edBlame: () => { closeCtx(); const ta = $('#edtext'), f = fileBy(S.ui.active); if (ta && f) { S.ui.blame = { path: f.path, line: edLine(ta.value, ta.selectionStart) }; drawBlame(f); } },
  closeTab: a => { if (a === MRG) return mrgClose(false); S.ui.open = S.ui.open.filter(x => x !== a); S.ui.diffs = S.ui.diffs.filter(d => d.id !== a); if (a === '__log') S.ui.logOpen = false; if (S.ui.active === a) S.ui.active = S.ui.open[0] || (S.ui.diffs[0] && S.ui.diffs[0].id) || (S.ui.logOpen ? '__log' : null); render(); },
  vsTheme: (a, el) => { __mockBridge.theme.vs = el.value; render(); },
  saveFile: a => saveFile(a),
  statusClose: () => { S.ui.statusOpen = false; render(); },
  env: (a, el) => { S.env[a] = el.checked; if (a === 'colleague' && el.checked && S.headRev <= S.wcRev) S.headRev = S.wcRev + 1;   // un collega committa: l'indicatore diventa arancio
 if (a === 'gh' && el.checked) S.env.ghInstalled = true; if (a === 'ghInstalled' && !el.checked) S.env.gh = false; prqRefresh(); render(); },
  simChange: () => simulateChange(),
  restart: () => restartVS(),
  branchSel: (a, el) => { S.branch = el.value; if (S.vm.wcPath) vmRefresh(); render(); },
  seSub: (a, el) => { const r = el.getBoundingClientRect(); ctxMenu(r.right - 4, r.top, [{ label: 'SVN Update', act: 'seOp', arg: 'update', arg2: a }, { label: 'SVN Commit...', act: 'seOp', arg: 'commit', arg2: a }, '-', { label: 'Check for Modifications', act: 'seOp', arg: 'diff', arg2: a }, { label: 'Show Log', act: 'seOp', arg: 'log', arg2: a }, '-', { label: 'SVN Add', act: 'seOp', arg: 'add', arg2: a }, { label: 'SVN Revert', act: 'seOp', arg: 'revert', arg2: a }, { label: 'Add to ignore list', act: 'seOp', arg: 'ign', arg2: a }], true); },
  seOp: (a, el) => { closeCtx(); seOp(a, el.dataset.arg2); },
  sectx: (a, el) => { closeCtx(); toast(L('In questa demo funzionano solo le voci di SVN', 'In this demo only the SVN items work')); },
};
document.addEventListener('click', e => {
  const inCtx = e.target.closest('.ctx'); if (!inCtx) closeCtx();
  if (!e.target.closest('.menubar') && S.ui.menu) { S.ui.menu = null; S.ui.sub = false; render(); }
  const el = e.target.closest('[data-act]'); if (!el || el.tagName === 'SELECT') return;
  if (el.tagName === 'A') e.preventDefault();
  const fn = ACT[el.dataset.act]; if (fn) { if (el.dataset.act === 'closeTab') e.stopPropagation(); fn(el.dataset.arg, el, e); }
});
document.addEventListener('change', e => { const el = e.target; if (el.tagName === 'SELECT' && el.dataset.act) ACT[el.dataset.act](el.dataset.arg, el, e); });
document.addEventListener('input', e => {
  const el = e.target;
  if (el.id === 'mrgText') { S.ui.merge.text = el.value; S.ui.merge.typed = true; return mrgState(); }
  if (el.dataset && el.dataset.mrg) { const m = S.ui.merge, [i, k] = el.dataset.mrg.split('|'); m.parts[i][k] = el.checked; m.typed = false; m.text = mrgText(m); m.n++; return render(); }
  if (el.id === 'edtext') { S.ui.blame = null; if ($('#blame')) $('#blame').remove(); const f = S.ui.active; S.ui.buf[f] = el.value; const g = $('#gut'); if (g) g.textContent = Array.from({ length: el.value.split('\n').length }, (_, i) => i + 1).join('\n'); return; }
  const m = el.dataset && el.dataset.model; if (!m) return;
  const [o, k] = m.split('.'); S[o][k] = el.type === 'number' ? (+el.value || 0) : el.value;
});
document.addEventListener('contextmenu', e => {
  if (e.target.id === 'edtext') { e.preventDefault(); return ctxMenu(e.clientX, e.clientY, [{ label: L('Taglia', 'Cut'), act: 'sectx', off: true }, { label: L('Copia', 'Copy'), act: 'sectx', off: true }, '-', { label: 'SVN: Revert Selected Changes', act: 'edRevert' }, { label: 'SVN: Who Changed This Line', act: 'edBlame' }]); }
  const se = e.target.closest('[data-sectx]');
  if (se) { e.preventDefault(); const t = se.dataset.sectx; return ctxMenu(e.clientX, e.clientY, [...(t.startsWith('file|') ? [{ label: L('Apri', 'Open'), act: 'openFile', arg: t.slice(5) }, '-'] : []), { label: L('Taglia', 'Cut'), act: 'sectx', off: true }, { label: L('Elimina', 'Delete'), act: 'sectx', off: true }, '-', { label: 'SVN  ▸', act: 'seSub', arg: t }]); }
});
document.addEventListener('keydown', e => {
  if (e.key === 'Escape') {
    if ($('#ctxhost').firstChild) return closeCtx();
    if (mstack.length) { mstack[mstack.length - 1].cancel(); return; }
    if (S.ui.menu) { S.ui.menu = null; S.ui.sub = false; render(); }
    return;
  }
  if (e.key === 'Tab' && mstack.length) {
    const el = mstack[mstack.length - 1].el, f = $$('button:not(:disabled),input,select,textarea,[contenteditable]', el); if (!f.length) return;
    const i = f.indexOf(document.activeElement);
    if (e.shiftKey && i <= 0) { e.preventDefault(); f[f.length - 1].focus(); } else if (!e.shiftKey && i === f.length - 1) { e.preventDefault(); f[0].focus(); }
  }
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's' && e.target.id === 'edtext') { e.preventDefault(); saveFile(S.ui.active); }
});

// ---------- avvio ----------
function startMode(mode) {
  const panelOpen = mode !== 'guide' && (S && S.ui ? S.ui.panelOpen : innerWidth >= 1500);
  while (mstack.length) { const m = mstack.pop(); m.el.remove(); } syncModals(); closeCtx();
  S = freshState(mode); S.ui.panelOpen = panelOpen;
  render();
}
S = freshState('free');   // esempio completo (tutti gli stati di svn): lo usano i test e gli screenshot; i visitatori partono da guide.js
startMode('free');
