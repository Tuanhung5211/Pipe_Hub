/**
 * steam-ref-capture.js — Chụp giao diện Steam thật làm mẫu cho Pipe_Hub (đợt STEAM_REF).
 *
 * Luật chống lặp (bắt buộc giữ nguyên khi chạy lại):
 * - Trang chi tiết game (/app/{id}) tối đa 3 lần: 1 miễn phí, 1 giảm giá, 1 nhiều đánh giá.
 * - Đúng thứ tự danh sách A; mỗi trang tối đa 2 lần thử; cách nhau >= 3 giây; tối đa 30 trang.
 * - Không đăng nhập, không mua/thêm giỏ hàng thật. Cookie birthtime=631152001 cho cổng tuổi.
 *
 * Chạy: npm i playwright && npx playwright install chromium  (ở thư mục có node_modules)
 *       node tools/steam-ref-capture.js
 * Đầu ra: ref/web/{nn}-{ten}-{rong}.png, ref/parts/*.png, ref/measurements.json
 */
const fs = require("fs");
const path = require("path");
const { chromium } = require("playwright");

const ROOT = path.join(__dirname, "..");
const WEB_DIR = path.join(ROOT, "ref", "web");
const PARTS_DIR = path.join(ROOT, "ref", "parts");
const MEASURE_PATH = path.join(ROOT, "ref", "measurements.json");
fs.mkdirSync(WEB_DIR, { recursive: true });
fs.mkdirSync(PARTS_DIR, { recursive: true });

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const stamp = () => new Date().toISOString();
const Q = "?l=vietnamese&cc=vn";
const BASE = "https://store.steampowered.com";

// Thứ tự A. Trang chi tiết (mục 8) gồm đúng 3 game: miễn phí / giảm giá / nhiều đánh giá.
const PAGES = [
  { nn: "01", ten: "home", url: `${BASE}/${Q}` },
  { nn: "02", ten: "explore", url: `${BASE}/explore/${Q}` },
  { nn: "03", ten: "specials", url: `${BASE}/specials${Q}` },
  { nn: "04", ten: "topselling", url: `${BASE}/charts/topselling/VN${Q}` },
  { nn: "05", ten: "charts", url: `${BASE}/charts/${Q}` },
  { nn: "06", ten: "search-rpg", url: `${BASE}/search/?term=rpg${Q}` },
  { nn: "07", ten: "category", url: null }, // lấy từ menu trang chủ ở bước 1
  { nn: "08a", ten: "app-free-cs2", url: `${BASE}/app/730/CounterStrike_2/${Q}`, appDetail: true },
  { nn: "08b", ten: "app-sale-dbd", url: `${BASE}/app/381210/Dead_by_Daylight/${Q}`, appDetail: true },
  { nn: "08c", ten: "app-popular-eldenring", url: `${BASE}/app/1245620/ELDEN_RING/${Q}`, appDetail: true },
  { nn: "09", ten: "cart-empty", url: `${BASE}/cart/${Q}` },
  { nn: "10", ten: "support", url: `https://help.steampowered.com/${Q}` },
];

// Thành phần chụp clip (parts/) gắn với trang chứa chúng — chụp ngay trong lượt vào trang đó.
const COMPONENTS = {
  "01": [{ file: "menu-global-header.png", selectors: [".global_header"] }],
  "03": [{ file: "the-uu-dai.png", selectors: [".search_result_row", ".special_offer", ".discount_block"] }],
  "06": [
    { file: "hang-ket-qua-tim-kiem.png", selectors: [".search_result_row"] },
    { file: "bo-loc-tim-kiem.png", selectors: ["#search_filters", "#filter_block", ".search_filter_block"] },
  ],
  "08a": [{ file: "hero-media.png", selectors: [".game_header_image_full", "#game_area_carousel .game_header_image_full", "#game_area_carousel img"] }],
  "08b": [
    { file: "o-gia-chip-giam-gia.png", selectors: [".discount_block"] },
    { file: "khung-mua-game.png", selectors: [".game_area_purchase_game_wrapper"] },
  ],
  "08c": [{ file: "nhan-danh-gia.png", selectors: [".user_reviews_summary_row", ".game_review_summary"] }],
};

// Số đo DOM trích cho từng thành phần + khối chính của trang.
const MEASURE_SELECTORS = {
  globalHeader: ".global_header",
  mainColumn: ".home_page_content, #page_content, .page_content",
  heroMedia: ".game_header_image_full",
  buyBox: ".game_area_purchase_game_wrapper",
  discountBlock: ".discount_block",
  discountPct: ".discount_pct",
  finalPrice: ".discount_final_price",
  reviewSummary: ".user_reviews_summary_row, .game_review_summary",
  searchRow: ".search_result_row",
  searchFilter: "#search_filters, #filter_block",
  storeNav: ".store_nav_bg",
};

async function autoScroll(page) {
  await page.evaluate(async () => {
    const step = 700;
    const delay = (ms) => new Promise((r) => setTimeout(r, ms));
    let y = 0;
    while (y < document.body.scrollHeight) {
      y += step;
      window.scrollTo(0, y);
      await delay(220);
    }
    window.scrollTo(0, 0);
  }).catch(() => {});
  await page.waitForLoadState("networkidle", { timeout: 15000 }).catch(() => {});
  await sleep(900);
}

async function measure(page, selectors) {
  const out = {};
  for (const [key, sel] of Object.entries(selectors)) {
    try {
      const m = await page.evaluate((s) => {
        const el = document.querySelector(s);
        if (!el) return null;
        const r = el.getBoundingClientRect();
        const cs = getComputedStyle(el);
        return {
          selector: s,
          width: Math.round(r.width),
          height: Math.round(r.height),
          color: cs.color,
          backgroundColor: cs.backgroundColor,
          fontFamily: cs.fontFamily,
          fontSize: cs.fontSize,
          fontWeight: cs.fontWeight,
          padding: cs.padding,
          borderRadius: cs.borderRadius,
        };
      }, sel);
      if (m) out[key] = m;
    } catch { /* trang không có thành phần này */ }
  }
  return out;
}

async function clipComponents(page, comps) {
  for (const comp of comps || []) {
    for (const sel of comp.selectors) {
      try {
        const handle = await page.$(sel);
        if (!handle) continue;
        await handle.scrollIntoViewIfNeeded();
        await sleep(600);
        await handle.screenshot({ path: path.join(PARTS_DIR, comp.file) });
        console.log(`  part ${comp.file} <- ${sel}`);
        break;
      } catch (e) {
        console.log(`  part ${comp.file} FAIL (${sel}): ${e.message.split("\n")[0]}`);
      }
    }
  }
}

async function capturePage(page, entry, measurements) {
  await page.setViewportSize({ width: 1920, height: 1080 });
  await page.goto(entry.url, { waitUntil: "domcontentloaded", timeout: 90000 });
  await page.waitForLoadState("networkidle", { timeout: 20000 }).catch(() => {});
  await autoScroll(page);

  const title = await page.title();
  const file1920 = path.join(WEB_DIR, `${entry.nn}-${entry.ten}-1920.png`);
  await page.screenshot({ path: file1920, fullPage: true });

  // Số đo DOM + clip thành phần ở viewport 1920 (trang chi tiết: vẫn trong lượt vào này).
  const m = await measure(page, MEASURE_SELECTORS);
  measurements.pages[entry.ten] = { url: entry.url, title, at: stamp(), components: m };
  fs.writeFileSync(MEASURE_PATH, JSON.stringify(measurements, null, 2));
  await clipComponents(page, COMPONENTS[entry.nn]);

  await page.setViewportSize({ width: 1280, height: 800 });
  await sleep(1800);
  const file1280 = path.join(WEB_DIR, `${entry.nn}-${entry.ten}-1280.png`);
  await page.screenshot({ path: file1280, fullPage: true });

  console.log(`[${entry.nn}] ${entry.ten} OK title="${title}"`);
  return { title, files: [file1920, file1280] };
}

(async () => {
  const browser = await chromium.launch({ headless: true });
  const context = await browser.newContext({
    locale: "vi-VN",
    timezoneId: "Asia/Ho_Chi_Minh",
    userAgent: "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36",
  });
  await context.addCookies([
    { name: "birthtime", value: "631152001", domain: ".steampowered.com", path: "/" },
    { name: "birthtime", value: "631152001", domain: ".steampowered.com", path: "/" },
  ]);
  const page = await context.newPage();

  const measurements = { generatedAt: stamp(), pages: {}, notes: [] };
  const results = [];

  for (let i = 0; i < PAGES.length; i++) {
    const entry = PAGES[i];
    if (i > 0) await sleep(3100); // truy cập nhẹ nhàng: cách nhau >= 3 giây
    if (!entry.url) {
      console.log(`[${entry.nn}] SKIP: chua tim duoc URL danh muc tu trang chu`);
      results.push({ ...entry, status: "SKIP", reason: "no category url" });
      continue;
    }

    let done = false;
    for (let attempt = 1; attempt <= 2 && !done; attempt++) {
      try {
        const r = await capturePage(page, entry, measurements);
        results.push({ ...entry, status: "OK", attempt, ...r });
        done = true;
        // Sau trang chu: lay URL danh muc dau tien cho muc 7.
        if (entry.nn === "01") {
          try {
            const catUrl = await page.evaluate(() => {
              const links = [...document.querySelectorAll('a[href*="/category/"]')];
              const a = links.find((x) => /\/category\/[^/]+\/?(\?|$)/.test(x.href));
              return a ? a.href : (links[0] ? links[0].href : null);
            });
            const cat = PAGES.find((p) => p.nn === "07");
            if (catUrl) {
              cat.url = catUrl.includes("?") ? catUrl : `${catUrl}${Q}`;
              console.log(`  category URL <- ${cat.url}`);
            }
          } catch { /* bo qua, muc 7 se SKIP */ }
        }
      } catch (e) {
        console.log(`[${entry.nn}] ${entry.ten} attempt ${attempt} FAIL: ${e.message.split("\n")[0]}`);
        if (attempt === 2) results.push({ ...entry, status: "SKIP", reason: e.message.split("\n")[0] });
        await sleep(2000);
      }
    }
  }

  fs.writeFileSync(MEASURE_PATH, JSON.stringify(measurements, null, 2));
  fs.writeFileSync(path.join(ROOT, "ref", "capture-results.json"), JSON.stringify(results, null, 2));
  console.log("DONE", JSON.stringify(results.map((r) => `${r.nn}:${r.status}`)));
  await browser.close();
})().catch((e) => { console.error("FATAL", e); process.exit(1); });
