/**
 * steam-ref-fixparts.js — Bổ sung các thành phần thiếu của đợt STEAM_REF:
 * menu-global-header (trang chủ), the-uu-dai (specials), bo-loc-tim-kiem + chụp lại
 * trang Tìm kiếm đúng term=rpg. Mỗi trang tối đa là lần thử thứ 2 theo luật chống lặp.
 */
const fs = require("fs");
const path = require("path");
const { chromium } = require("playwright");

const ROOT = path.join(__dirname, "..");
const WEB_DIR = path.join(ROOT, "ref", "web");
const PARTS_DIR = path.join(ROOT, "ref", "parts");
const MEASURE_PATH = path.join(ROOT, "ref", "measurements.json");
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

async function autoScroll(page) {
  await page.evaluate(async () => {
    const delay = (ms) => new Promise((r) => setTimeout(r, ms));
    let y = 0;
    while (y < document.body.scrollHeight) { y += 700; window.scrollTo(0, y); await delay(220); }
    window.scrollTo(0, 0);
  }).catch(() => {});
  await page.waitForLoadState("networkidle", { timeout: 15000 }).catch(() => {});
  await sleep(900);
}

async function clipFirst(page, selectors, outFile, label) {
  for (const sel of selectors) {
    const handle = await page.$(sel);
    if (!handle) continue;
    try {
      await handle.scrollIntoViewIfNeeded();
      await sleep(600);
      await handle.screenshot({ path: path.join(PARTS_DIR, outFile) });
      console.log(`part ${outFile} <- ${sel}`);
      return true;
    } catch (e) {
      console.log(`part ${outFile} FAIL ${sel}: ${e.message.split("\n")[0]}`);
    }
  }
  console.log(`part ${outFile} NOT FOUND (${label})`);
  return false;
}

(async () => {
  const browser = await chromium.launch({ headless: true });
  const context = await browser.newContext({
    locale: "vi-VN", timezoneId: "Asia/Ho_Chi_Minh",
    userAgent: "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36",
  });
  await context.addCookies([{ name: "birthtime", value: "631152001", domain: ".steampowered.com", path: "/" }]);
  const page = await context.newPage();
  await page.setViewportSize({ width: 1920, height: 1080 });

  // 1) Menu toàn cục từ trang chủ (selector đúng là #global_header).
  await page.goto("https://store.steampowered.com/?l=vietnamese&cc=vn", { waitUntil: "domcontentloaded", timeout: 90000 });
  await page.waitForLoadState("networkidle", { timeout: 20000 }).catch(() => {});
  await sleep(1500);
  await clipFirst(page, ["#global_header", ".global_header", "header", ".global_header_content"], "menu-global-header.png", "home");
  await sleep(3100);

  // 2) Thẻ ưu đãi từ trang specials.
  await page.goto("https://store.steampowered.com/specials?l=vietnamese&cc=vn", { waitUntil: "domcontentloaded", timeout: 90000 });
  await page.waitForLoadState("networkidle", { timeout: 20000 }).catch(() => {});
  await autoScroll(page);
  const counts = await page.evaluate(() => ({
    row: document.querySelectorAll(".search_result_row").length,
    offer: document.querySelectorAll(".special_offer").length,
    capsule: document.querySelectorAll(".store_capsule, .home_page_capsule").length,
  }));
  console.log("specials counts", counts);
  await clipFirst(page, [".search_result_row", ".special_offer", ".store_capsule", ".home_page_capsule"], "the-uu-dai.png", "specials");
  await sleep(3100);

  // 3) Tìm kiếm đúng term=rpg: chụp lại 2 viewport + hàng kết quả + bộ lọc.
  const url = "https://store.steampowered.com/search/?term=rpg&l=vietnamese&cc=vn";
  await page.goto(url, { waitUntil: "domcontentloaded", timeout: 90000 });
  await page.waitForLoadState("networkidle", { timeout: 20000 }).catch(() => {});
  await autoScroll(page);
  await page.screenshot({ path: path.join(WEB_DIR, "06-search-rpg-1920.png"), fullPage: true });
  await clipFirst(page, [".search_result_row"], "hang-ket-qua-tim-kiem.png", "search");

  // Bộ lọc: tìm khối chứa "Thu hẹp theo giá", leo lên cha tới khi rộng < 400px rồi clip theo rect.
  const filterInfo = await page.evaluate(() => {
    const all = [...document.querySelectorAll("div, span")];
    const hit = all.find((el) => el.childElementCount <= 3 && el.textContent && el.textContent.includes("Thu hẹp theo giá"));
    if (!hit) return null;
    let el = hit;
    while (el && el.getBoundingClientRect().width >= 400 && el.parentElement) el = el.parentElement;
    el.scrollIntoView({ block: "start" });
    const r = el.getBoundingClientRect();
    return { x: r.x, y: r.y, width: r.width, height: Math.min(r.height, window.innerHeight), tag: el.tagName, cls: el.className && String(el.className).slice(0, 80) };
  });
  console.log("filter container", filterInfo);
  if (filterInfo) {
    await sleep(800);
    const rect = await page.evaluate(() => {
      const all = [...document.querySelectorAll("div, span")];
      const hit = all.find((el) => el.childElementCount <= 3 && el.textContent && el.textContent.includes("Thu hẹp theo giá"));
      let el = hit;
      while (el && el.getBoundingClientRect().width >= 400 && el.parentElement) el = el.parentElement;
      const r = el.getBoundingClientRect();
      return { x: Math.max(0, r.x), y: Math.max(0, r.y), width: r.width, height: Math.min(r.height, window.innerHeight - Math.max(0, r.y)) };
    });
    await page.screenshot({ path: path.join(PARTS_DIR, "bo-loc-tim-kiem.png"), clip: rect });
    console.log("part bo-loc-tim-kiem.png <- clip rect", rect);
  }

  // Đo lại search page vào measurements.json (ghi đè mục search-rpg).
  const meas = JSON.parse(fs.readFileSync(MEASURE_PATH, "utf8"));
  const selMap = {
    mainColumn: ".home_page_content, #page_content, .page_content",
    searchRow: ".search_result_row",
    searchFilter: "#search_filters, #filter_block, .search_filter_block",
    discountBlock: ".discount_block",
    discountPct: ".discount_pct",
    finalPrice: ".discount_final_price",
  };
  const comps = {};
  for (const [key, sel] of Object.entries(selMap)) {
    const m = await page.evaluate((s) => {
      const el = document.querySelector(s);
      if (!el) return null;
      const r = el.getBoundingClientRect();
      const cs = getComputedStyle(el);
      return { selector: s, width: Math.round(r.width), height: Math.round(r.height), color: cs.color, backgroundColor: cs.backgroundColor, fontFamily: cs.fontFamily, fontSize: cs.fontSize, fontWeight: cs.fontWeight, padding: cs.padding, borderRadius: cs.borderRadius };
    }, sel);
    if (m) comps[key] = m;
  }
  meas.pages["search-rpg"] = { url, title: await page.title(), at: new Date().toISOString(), components: comps, note: "chup lai dung term=rpg (ban dau term bi dinh ?l=)" };
  fs.writeFileSync(MEASURE_PATH, JSON.stringify(meas, null, 2));

  await page.setViewportSize({ width: 1280, height: 800 });
  await sleep(1800);
  await page.screenshot({ path: path.join(WEB_DIR, "06-search-rpg-1280.png"), fullPage: true });
  console.log("search recapture OK:", await page.title());

  await browser.close();
  console.log("FIXPARTS DONE");
})().catch((e) => { console.error("FATAL", e); process.exit(1); });
