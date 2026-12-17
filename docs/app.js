// The transfer preview uses simulated numbers only. It never reads local files.
const $ = selector => document.querySelector(selector);
const $$ = selector => [...document.querySelectorAll(selector)];
const root = document.documentElement;
let bengali = false;
const words = (english, bn) => bengali ? bn : english;
const strings = $$('[data-bn]').map(el => [el, el.textContent]);
const viewer = $('#viewer');
const steps = $$('.step-head');
let selected = 0;

function selectStep(index) {
  selected = (index + steps.length) % steps.length;
  const heading = steps[selected];
  steps.forEach((button, i) => button.setAttribute('aria-expanded', i === selected));
  const src = bengali ? heading.dataset.bnSrc : heading.dataset.src;
  const title = heading.querySelector('[data-bn]').textContent;
  $('#screen').src = src;
  $('#screen').alt = 'FlowCopy - ' + title;
  if (viewer.open) {
    $('#viewer img').src = src;
    $('#viewer img').alt = $('#screen').alt;
    $('#viewer strong').textContent = title;
    $('#position').textContent = (selected + 1) + ' / ' + steps.length;
  }
}
steps.forEach((button, index) => {
  button.addEventListener('click', () => selectStep(index));
  button.addEventListener('keydown', e => {
    if (!['ArrowUp', 'ArrowDown'].includes(e.key)) return;
    e.preventDefault();
    selectStep(index + (e.key === 'ArrowUp' ? -1 : 1));
    steps[selected].focus();
  });
});
function showGuide() {
  if (!viewer.showModal) { location.hash = 'guide'; return; }
  viewer.showModal();
  viewer.setAttribute('aria-label', words('Product walkthrough','অ্যাপ ব্যবহারের ধাপ'));
  selectStep(selected);
}
$('.frame').onclick = showGuide;
$('.tour').onclick = event => {
  event.preventDefault();
  selectStep(0);
  showGuide();
};
$('.close').onclick = () => viewer.close();
$('.previous').onclick = () => selectStep(selected - 1);
$('.next').onclick = () => selectStep(selected + 1);
viewer.addEventListener('keydown', event => {
  if (event.key === 'ArrowLeft') selectStep(selected-1);
  if (event.key === 'ArrowRight') selectStep(selected+1);
});
viewer.onclick = event => {
  if (event.target !== viewer) return;
  const bounds = viewer.getBoundingClientRect();
  if (event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) viewer.close();
};

let done = 68000, rate = 454, time = 0;
const total = 100000;
let running = !matchMedia('(prefers-reduced-motion: reduce)').matches;
let inView = true;
const historyLine = Array.from({length: 105}, (_,i) =>
  Math.round(Math.min(1, (i+1)/12) * (386+42*Math.sin(i*.19)+31*Math.sin(i*.52)+18*Math.cos(i*1.8)+9*Math.sin(i*4.3))));
function drawGraph() {
  const line = historyLine.map((v,i) => (i ? 'L' : 'M') + (i*500/(historyLine.length-1)).toFixed(1) + ' ' + (93-v*.165).toFixed(1)).join(' ');
  $('#curve').setAttribute('d', line);
  $('#fill').setAttribute('d', line + ' L500 95 L0 95Z');
}
const demo = $('.demo');
const viewMode = $('#view-mode');
viewMode.hidden = false;
viewMode.onclick = () => {
  demo.classList.toggle('compact');
  demoText();
};
function demoText(){
  const completed = done >= total;
  demo.classList.toggle('still', !running);
  const compact = demo.classList.contains('compact');
  $('#view-mode span').textContent = compact ? words('Expand','বড় ভিউ') : words('Compact view','ছোট ভিউ');
  $('#view-mode path').setAttribute('d',compact ? 'M1 6V1H6M1 1L6 6M15 10V15H10M10 10L15 15' : 'M1 6H6V1M1 1L6 6M15 10H10V15M10 10L15 15');
  $('#state').textContent = completed ? words('Transfer complete','ট্রান্সফার সম্পন্ন') :
    running ? words('Copying files','ফাইল কপি হচ্ছে') : words('Paused','বিরতিতে');
  $('#pause span').textContent = completed ? words('Replay','আবার দেখুন') :
    running ? words('Pause','বিরতি') : words('Resume','চালু করুন');
  $('#pause use').setAttribute('href', running ? '#icon-pause' : '#play');
  $('#restart').hidden = completed;
  $('#restart').style.display = completed ? 'none' : '';
  paintValues();
}
function paintValues(){
  const pct = Math.floor(100 * done / total);
  $('#percent').textContent = pct + '%';
  $('#bar').style.width = (100 * done / total) + '%';
  $('#count').textContent = Math.floor(done).toLocaleString('en-US');
  $('#speed').textContent = (running ? rate : 0) + words(' files/s',' ফাইল/সেকেন্ড');
}
function restart(){
  running = true;
  done = 0;
  time = 0;
  historyLine.fill(0);
  drawGraph();
  demoText();
}
$('#restart').onclick = restart;
$('#pause').onclick = () => {
  if (done >= total) return restart();
  running = !running;
  demoText();
};
if ('IntersectionObserver' in window)
  new IntersectionObserver(entries => inView = entries[0].isIntersecting).observe($('.demo'));
setInterval(() => {
  if (!running || document.hidden || !inView || viewer.open) return;
  time++;
  if (time % 3 === 0) {
    rate = Math.round(402 + 44*Math.sin(time*.17)+28*Math.cos(time*.105)+23*Math.sin(time*.83));
    historyLine.push(rate);
    historyLine.shift();
    drawGraph();
  }
  done = Math.min(total, done + rate / 10);
  if (done === total) { running = false; demoText(); }
  else paintValues();
}, 100);

const menu = $('#links');
const burger = $('#burger');
function toggleMenu(open) {
  menu.classList.toggle('open',open);
  burger.setAttribute('aria-expanded',open);
  $('#burger use').setAttribute('href',open ? '#close' : '#menu');
}
burger.addEventListener('click', () => toggleMenu(!menu.classList.contains('open')));
document.addEventListener('click', e => { if (!burger.contains(e.target)) toggleMenu(false); });
document.addEventListener('keydown', e => { if (e.key === 'Escape' && menu.classList.contains('open')) {toggleMenu(false);burger.focus();} });
function language(bn) {
  bengali = bn;
  root.lang = bn ? 'bn' : 'en';
  strings.forEach(([el,en]) => el.textContent = bn ? el.dataset.bn : en);
  $('#language span').lang = bn ? 'en' : 'bn';
  $('#readme').href = 'https://github.com/AbdullahAlMaksud/FlowCopy/blob/main/' + (bn ? 'FlowCopy-BN.md' : 'README.md');
  $('.frame').setAttribute('aria-label',words('Enlarge app screenshot','স্ক্রিনশট বড় করে দেখুন'));
  document.title = words('FlowCopy - Fast file transfers for Windows','FlowCopy - Windows-এ দ্রুত ফাইল ট্রান্সফার');
  selectStep(selected);
  demoText();
}
$('#language').onclick = () => {
  language(!bengali);
  try { localStorage.setItem('flowcopy-lang',root.lang); } catch {}
};
function showVerify() {
  if (location.hash === '#verify') $('#verify').open = true;
}
$('a[href="#verify"]').addEventListener('click',() => $('#verify').open = true);
window.addEventListener('hashchange', showVerify);
let notification;
$$('.copy').forEach(btn => btn.onclick = async () => {
  const code = btn.previousElementSibling;
  let message;
  try {
    await navigator.clipboard.writeText(code.innerText);
    message = words('Copied to clipboard','কপি হয়েছে');
  } catch {
    const range = document.createRange();
    range.selectNodeContents(code);
    const selection = window.getSelection();
    selection.removeAllRanges();
    selection.addRange(range);
    message = words('Press Ctrl+C to copy','কপি করতে Ctrl+C চাপুন');
  }
  const toast = $('#notice');
  toast.textContent = message;
  toast.classList.add('visible');
  clearTimeout(notification);
  notification = setTimeout(() => toast.classList.remove('visible'),2200);
});
let saved;
try { saved = localStorage.getItem('flowcopy-lang'); } catch {}
root.classList.add('js');
drawGraph();
language(saved === 'bn');
showVerify();

// Ease discrete mouse-wheel steps. Leave touch, fine trackpad input, zoom and dialogs native.
const wheelMotion = matchMedia('(pointer: fine) and (prefers-reduced-motion: no-preference)');
let frame = 0, targetY = 0, startY = 0, startTime = 0;
function stopWheel() {
  cancelAnimationFrame(frame);
  frame = 0;
}
function easeWheel(now) {
  const t = Math.min(1, Math.max(0, (now - startTime) / 220));
  const top = targetY + (startY - targetY) * (1 - t) ** 3;
  window.scrollTo({top, behavior: 'instant'});
  frame = t < 1 ? requestAnimationFrame(easeWheel) : 0;
}
function onWheel(e) {
  const dy = e.deltaY;
  if (!e.cancelable || e.defaultPrevented || viewer.open || e.ctrlKey || e.metaKey ||
      e.altKey || e.shiftKey || e.deltaX || !dy || e.deltaMode === 2 ||
      (e.deltaMode === 0 && (!Number.isInteger(dy) || Math.abs(dy) < 60))) {
    stopWheel();
    return;
  }
  const pixels = e.deltaMode === 1 ? dy * 24 : dy;
  startY = window.scrollY;
  const base = frame && (targetY - startY) * pixels > 0 ? targetY : startY;
  targetY = Math.max(0, Math.min(root.scrollHeight - root.clientHeight, base + pixels));
  if (targetY === startY) return stopWheel();
  e.preventDefault();
  startTime = performance.now();
  if (!frame) frame = requestAnimationFrame(easeWheel);
}
function syncWheel() {
  stopWheel();
  window.removeEventListener('wheel', onWheel);
  if (wheelMotion.matches) window.addEventListener('wheel', onWheel, {passive: false});
}
for (const event of ['pointerdown', 'keydown', 'hashchange', 'pagehide']) {
  window.addEventListener(event, stopWheel, {passive: true, capture: true});
}
wheelMotion.addEventListener('change', syncWheel);
syncWheel();
