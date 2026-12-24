// Runs inside the video site during a break. It watches the current video, moves to the next one
// when it ends and reports what is on the screen. It never likes, follows, comments or reads the account.
(() => {
  'use strict';
  if (window.top !== window || window.__breakFeed) return;
  window.__breakFeed = true;
  const name = location.hostname;
  const tiktok = /(^|\.)tiktok\.com$/.test(name), insta = /(^|\.)instagram\.com$/.test(name);
  if (!tiktok && !insta) return;

  const one = s => document.querySelector(s), clock = () => performance.now();
  const post = m => { try { window.chrome.webview.postMessage(m); } catch (e) { } };
  const active = __ACTIVE__;             // false in the sign-in window: only the state is reported
  let volume = __VOLUME__, quiet = false, wait = false;
  let held = null, movedAt = 0, stillSince = 0, lastTime = -1, lastVideo = null, liveSince = 0;

  // TikTok has its own "Auto scroll" switch in the player menu and keeps the choice in this setting.
  // It is turned on once. If the user switches it off in the menu, the choice stays.
  if (tiktok && active) try { if (localStorage.getItem('auto_scroll') === null) localStorage.setItem('auto_scroll', '1'); } catch (e) { }

  const css = document.createElement('style');
  css.textContent = '*::-webkit-scrollbar{display:none!important}html{scrollbar-width:none!important}';
  const dress = () => { if (!css.isConnected && document.documentElement) document.documentElement.appendChild(css); };

  // The video that takes most of the screen.
  function current() {
    let best = null, most = innerWidth * innerHeight * .12;
    for (const v of document.querySelectorAll('video')) {
      const r = v.getBoundingClientRect();
      const s = Math.max(0, Math.min(r.right, innerWidth) - Math.max(r.left, 0)) * Math.max(0, Math.min(r.bottom, innerHeight) - Math.max(r.top, 0));
      if (s > most) { most = s; best = v; }
    }
    return best;
  }
  // The player around it, including letterboxed landscape videos.
  function frame(v) {
    if (tiktok) return v.closest('[data-e2e="feed-video"]') || v;
    const r = v.getBoundingClientRect();
    let f = v, e = v.parentElement;
    for (let i = 0; e && i < 6; i++, e = e.parentElement) {
      const p = e.getBoundingClientRect();
      if (Math.abs(p.width - r.width) > 2) break;
      if (p.height >= r.height - 2 && p.height < innerHeight * 1.02) f = e;
    }
    return f;
  }
  // A photo post has no video, only the same card.
  const card = () => tiktok ? [...document.querySelectorAll('[data-e2e="feed-video"]')].find(e => {
    const r = e.getBoundingClientRect(); return r.height > 60 && Math.abs(r.top + r.height / 2 - innerHeight / 2) < innerHeight * .3;
  }) : null;
  // "user", "guest" or nothing while the page is not ready. Taken from the visible menu of the site.
  function who() {
    if (tiktok) {
      if (/^\/(login|signup)/.test(location.pathname) || one('[data-e2e="top-login-button"]')) return 'guest';
      return one('[data-e2e="nav-foryou"]') && document.readyState === 'complete' ? 'user' : '';
    }
    if (/^\/accounts\/(login|emailsignup)/.test(location.pathname) || one('a[href*="/accounts/login"]')) return 'guest';
    return one('a[href^="/direct/"]') ? 'user' : '';
  }
  const blocked = () => tiktok ? !!one('[data-e2e="login-modal"]') : /^\/(accounts|challenge)\//.test(location.pathname) || !!one('[role="dialog"] input[type="password"]');

  function scroll(v) {
    for (let e = v && v.parentElement; e && e !== document.documentElement; e = e.parentElement) {
      if (e.scrollHeight < e.clientHeight + 80 || e.clientHeight < innerHeight * .5) continue;
      const s = getComputedStyle(e);
      if (s.scrollSnapType !== 'none' || /auto|scroll/.test(s.overflowY)) { e.scrollBy({ top: e.clientHeight, behavior: 'smooth' }); return; }
    }
    window.scrollBy({ top: innerHeight, behavior: 'smooth' });
  }
  function next() {
    if (!active || clock() - movedAt < 1300 || blocked()) return;
    movedAt = clock(); stillSince = liveSince = 0;
    const v = current();
    // The site's own button comes first, scrolling is a fallback.
    const bar = [...document.querySelectorAll('[role="toolbar"] [role="button"],[role="toolbar"] button')];
    const button = tiktok ? one('[data-e2e="feed-navigation-next"]') : bar.length === 2 ? bar[1] : null;
    if (button && !button.disabled && button.getAttribute('aria-disabled') !== 'true') {
      button.click();
      setTimeout(() => { if (v && current() === v) scroll(v); }, 1500);
    } else scroll(v);
  }
  // The site may continue by itself, so it gets the first chance.
  function finished(v) {
    const page = location.href;
    setTimeout(() => { if (current() === v && location.href === page && !wait) next(); }, 900);
  }
  document.addEventListener('ended', e => { if (e.target === current()) finished(e.target); }, true);
  // The volume is set before the first sound of a new video.
  document.addEventListener('play', e => { if (/^(VIDEO|AUDIO)$/.test(e.target.tagName)) sound(e.target, true); }, true);
  document.addEventListener('playing', e => { if (e.target === current()) { stillSince = 0; sound(e.target, true); } }, true);

  function sound(v, now) {
    if (!v || !active) return;
    const goal = volume * (quiet ? .13 : 1);
    if (volume > 0 && v.muted) v.muted = false;
    if (volume === 0 && !v.muted) v.muted = true;
    const d = goal - v.volume;
    if (Math.abs(d) > .012) put(v, now ? goal : v.volume + Math.sign(d) * Math.min(Math.abs(d), .09));
  }
  // The site sets its own volume for every new video. It is corrected at once, without a loud moment.
  const mine = new WeakMap();
  function put(v, x) { x = Math.max(0, Math.min(1, x)); mine.set(v, x); v.volume = x; }
  document.addEventListener('volumechange', e => {
    const v = e.target;
    if (!active || v.paused || !/^(VIDEO|AUDIO)$/.test(v.tagName)) return;
    const set = mine.get(v);
    if (set === undefined || Math.abs(v.volume - set) > .004) sound(v, true);
  }, true);
  // Photo posts play their music in a separate element. It follows the same volume and the same pause.
  const music = () => [...document.querySelectorAll('audio')];
  let silenced = [];
  setInterval(() => {
    const v = current(); if (v && !v.paused) sound(v, false);
    for (const a of music()) if (!a.paused) sound(a, false);
  }, 45);

  setInterval(() => {
    if (active) dress();
    const v = current(), t = clock();
    let playing = false;
    if (active && wait) for (const a of music()) { if (!a.paused) { a.pause(); if (!silenced.includes(a)) silenced.push(a); } }
    else if (silenced.length) { for (const a of silenced) if (a.isConnected && a.paused) a.play().catch(() => { }); silenced = []; }
    if (v) {
      if (wait) { if (!v.paused) { v.pause(); held = v; } }
      else if (held) { if (held === v && v.paused) v.play().catch(() => { }); held = null; }
      playing = !v.paused && v.readyState > 2;
      // Some players repeat the video without the "ended" event.
      if (v === lastVideo && v.duration > 1 && lastTime > v.duration - .7 && v.currentTime < .6 && !v.paused) finished(v);
      if (v !== lastVideo) liveSince = 0;
      if (playing && !isFinite(v.duration)) { liveSince = liveSince || t; if (t - liveSince > 20000) next(); }
      if (v !== lastVideo || v.currentTime !== lastTime) stillSince = 0;
      lastVideo = v; lastTime = v.currentTime;
    }
    // Photo posts and stalled videos would stop the feed.
    if (!wait && !blocked() && document.readyState === 'complete') {
      if (!playing) { stillSince = stillSince || t; if (t - stillSince > (music().some(a => !a.paused) ? 15000 : 9000)) { stillSince = 0; next(); } }
    } else stillSince = 0;
    const f = v ? frame(v) : card(), r = f ? f.getBoundingClientRect() : { left: 0, top: 0, width: 0, height: 0 };
    // The music of a photo post counts as playback, otherwise the feed would look as if it never started.
    post({ play: playing || music().some(a => !a.paused), ready: document.readyState === 'complete', x: r.left, y: r.top, w: r.width, h: r.height, vw: innerWidth, vh: innerHeight, who: who(), blocked: blocked(), loud: v ? (v.muted ? 0 : v.volume) : 0,
      url: location.origin + location.pathname, part: v && isFinite(v.duration) && v.duration > 0 ? v.currentTime / v.duration : 0 });
  }, 400);

  try {
    window.chrome.webview.addEventListener('message', e => {
      const m = e.data || {};
      if (typeof m.volume === 'number') volume = Math.max(0, Math.min(1, m.volume));
      if (typeof m.quiet === 'boolean') quiet = m.quiet;
      if (typeof m.wait === 'boolean') wait = m.wait;
      if (m.next) { movedAt = 0; next(); }
    });
    // The program answers with the volume, and whether somebody is speaking or nobody is there.
    post({ hello: true });
  } catch (e) { }
})();
