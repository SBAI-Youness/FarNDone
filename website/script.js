// FarNDone website: interactive app demo, menu, screen zoom and live GitHub stats.
// No libraries: plain JavaScript, so it can be hosted as static files.

(function () {
  "use strict";

  const $ = function (id) { return document.getElementById(id); };
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  /* =====================================================================
     1. The fake PC: cursor, slides, pop-ups
     ===================================================================== */

  const screen = $("pcScreen");
  const cursor = $("cursor");
  const slide = $("slide");
  const menu = $("pcMenu");
  const pcButtons = Array.from(screen.querySelectorAll(".pc__btn"));

  const slides = [
    { title: "Pair once", text: "Scan the QR code shown on the PC and click Allow." },
    { title: "Move & click", text: "Your phone becomes a trackpad: tap to click, drag to select." },
    { title: "Present anywhere", text: "Next, previous, black screen, and a gyroscope laser pointer." }
  ];
  let slideIndex = 0;
  let cx = 0, cy = 0;   // cursor position in pixels inside the PC screen

  function placeCursor() {
    const r = screen.getBoundingClientRect();
    cx = Math.max(0, Math.min(r.width - 4, cx));
    cy = Math.max(0, Math.min(r.height - 4, cy));
    cursor.style.transform = "translate(" + cx + "px," + cy + "px)";
    const hovered = buttonUnderCursor();
    pcButtons.forEach(function (b) { b.classList.toggle("is-hover", b === hovered); });
  }

  function buttonUnderCursor() {
    const s = screen.getBoundingClientRect();
    return pcButtons.find(function (b) {
      const r = b.getBoundingClientRect();
      return s.left + cx >= r.left && s.left + cx <= r.right && s.top + cy >= r.top && s.top + cy <= r.bottom;
    });
  }

  function showSlide(index) {
    slideIndex = (index + slides.length) % slides.length;
    $("slideNum").textContent = (slideIndex + 1) + " / " + slides.length;
    $("slideTitle").textContent = slides[slideIndex].title;
    $("slideText").textContent = slides[slideIndex].text;
    $("appSlideHeader").textContent = "Slide " + (slideIndex + 1) + " · Notes";
  }

  function ring() {
    if (reduceMotion) return;
    const r = document.createElement("span");
    r.className = "click-ring";
    r.style.left = cx + "px";
    r.style.top = cy + "px";
    screen.appendChild(r);
    setTimeout(function () { r.remove(); }, 500);
  }

  // Volume / media pop-up on the PC, like the operating system shows
  let osdTimer = null;
  function showOsd(text, percent) {
    $("pcOsdText").textContent = text;
    $("pcOsdBar").parentElement.hidden = percent === undefined;
    if (percent !== undefined) $("pcOsdBar").style.width = percent + "%";
    $("pcOsd").hidden = false;
    clearTimeout(osdTimer);
    osdTimer = setTimeout(function () { $("pcOsd").hidden = true; }, 1300);
  }

  /* =====================================================================
     2. The message strip: what travels between phone and PC (docs/PROTOCOL.md)
     ===================================================================== */

  const log = $("wireLog");
  function send(message, fromPc) {
    const li = document.createElement("li");
    li.textContent = JSON.stringify(Object.assign({ v: 1 }, message));
    if (fromPc) li.className = "is-pc";
    log.appendChild(li);
    while (log.children.length > 9) log.removeChild(log.firstChild);
  }

  /* =====================================================================
     3. The phone: settings shared by all tabs, toast, tabs
     ===================================================================== */

  // Same settings as the Media screen of the app (they stay on the phone)
  const SPEEDS = [{ name: "Slow", factor: 0.6 }, { name: "Medium", factor: 1 }, { name: "Fast", factor: 1.6 }];
  const settings = { speed: 1, natural: true, keep: true };

  let toastTimer = null;
  function toast(text) {
    $("appToast").textContent = text;
    $("appToast").hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { $("appToast").hidden = true; }, 1800);
  }

  // Bottom bar: show one screen at a time, like the real app
  const tabs = Array.from(document.querySelectorAll(".app-nav button"));
  const views = Array.from(document.querySelectorAll(".app-view"));
  tabs.forEach(function (tab) {
    tab.addEventListener("click", function () {
      tabs.forEach(function (t) { t.classList.toggle("is-active", t === tab); });
      views.forEach(function (v) { v.hidden = v.dataset.view !== tab.dataset.tab; });
      $("appToast").hidden = true;
    });
  });

  // Any touch on the phone stops the automatic demo
  $("phone").addEventListener("pointerdown", function () { stopAutoplay(); });

  /* =====================================================================
     4. Trackpad tab: drag = move, tap = click, two taps = double click
     ===================================================================== */

  const pad = $("touchpad");
  const strip = $("scrollStrip");

  // The phone pad is small and the PC screen is bigger: scale the movement up
  function speed() {
    const padWidth = pad.getBoundingClientRect().width || 200;
    return (screen.getBoundingClientRect().width / padWidth) * 1.1 * SPEEDS[settings.speed].factor;
  }

  function leftClick(count) {
    send({ t: "click", btn: "left", n: count });
    ring();
    if (!menu.hidden) { menu.hidden = true; return; }
    const target = buttonUnderCursor();
    if (!target) return;
    target.classList.add("is-pressed");
    setTimeout(function () { target.classList.remove("is-pressed"); }, 120);
    showSlide(slideIndex + (target.dataset.target === "next" ? 1 : -1));
  }

  function rightClick() {
    send({ t: "click", btn: "right", n: 1 });
    menu.style.left = cx + "px";
    menu.style.top = cy + "px";
    menu.hidden = false;
  }

  let dragging = false, startX = 0, startY = 0, lastX = 0, lastY = 0, startTime = 0, moved = 0;
  let pendingDx = 0, pendingDy = 0, lastTapTime = 0, finger = null;

  pad.addEventListener("pointerdown", function (e) {
    dragging = true;
    pad.setPointerCapture(e.pointerId);
    startX = lastX = e.clientX;
    startY = lastY = e.clientY;
    startTime = performance.now();
    moved = 0;
    finger = document.createElement("span");
    finger.className = "finger";
    pad.appendChild(finger);
    moveFinger(e);
  });

  pad.addEventListener("pointermove", function (e) {
    if (!dragging) return;
    const dx = e.clientX - lastX, dy = e.clientY - lastY;
    lastX = e.clientX;
    lastY = e.clientY;
    moved = Math.max(moved, Math.hypot(e.clientX - startX, e.clientY - startY));
    cx += dx * speed();
    cy += dy * speed();
    pendingDx += dx * SPEEDS[settings.speed].factor;
    pendingDy += dy * SPEEDS[settings.speed].factor;
    placeCursor();
    moveFinger(e);
  });

  function endTouch() {
    if (!dragging) return;
    dragging = false;
    if (finger) { finger.remove(); finger = null; }
    flushMove();
    if (moved < 6 && performance.now() - startTime < 300) {
      const now = performance.now();
      if (now - lastTapTime < 350) { leftClick(2); lastTapTime = 0; }
      else { leftClick(1); lastTapTime = now; }
    }
  }
  pad.addEventListener("pointerup", endTouch);
  pad.addEventListener("pointercancel", endTouch);

  function moveFinger(e) {
    const r = pad.getBoundingClientRect();
    finger.style.left = (e.clientX - r.left) + "px";
    finger.style.top = (e.clientY - r.top) + "px";
  }

  // The real app batches movement every ~16 ms; here we batch more so the strip stays readable
  function flushMove() {
    const dx = Math.round(pendingDx), dy = Math.round(pendingDy);
    if (dx !== 0 || dy !== 0) send({ t: "move", dx: dx, dy: dy });
    pendingDx = 0;
    pendingDy = 0;
  }
  setInterval(function () { if (dragging) flushMove(); }, 140);

  // Scroll strip: like a mouse wheel, it changes slides in a presentation
  let scrollLastY = 0, scrollAccum = 0, scrolling = false;
  strip.addEventListener("pointerdown", function (e) {
    scrolling = true;
    scrollLastY = e.clientY;
    scrollAccum = 0;
    strip.setPointerCapture(e.pointerId);
  });
  strip.addEventListener("pointermove", function (e) {
    if (!scrolling) return;
    scrollAccum += e.clientY - scrollLastY;
    scrollLastY = e.clientY;
    if (Math.abs(scrollAccum) >= 28) {
      // Natural scrolling (Media tab setting) flips the direction, like on the phone
      let step = scrollAccum > 0 ? -1 : 1;
      if (!settings.natural) step = -step;
      send({ t: "scroll", dy: step });
      showSlide(slideIndex + (step < 0 ? 1 : -1));
      scrollAccum = 0;
    }
  });
  strip.addEventListener("pointerup", function () { scrolling = false; });
  strip.addEventListener("pointercancel", function () { scrolling = false; });

  $("leftClick").addEventListener("click", function () { leftClick(1); });
  $("rightClick").addEventListener("click", rightClick);

  /* =====================================================================
     5. Connect tab: transport switch and saved PCs
     ===================================================================== */

  document.querySelectorAll("[data-transport]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      document.querySelectorAll("[data-transport]").forEach(function (b) { b.classList.toggle("is-on", b === btn); });
      const bluetooth = btn.dataset.transport === "bluetooth";
      // Same JSON messages, only the pipe changes
      $("wireLabel").textContent = bluetooth ? "Bluetooth RFCOMM" : "ws://pc:8765/ws";
      toast(bluetooth ? "Same messages, sent over Bluetooth" : "Same messages, sent over Wi-Fi");
    });
  });

  $("appScan").addEventListener("click", function () {
    toast("The camera opens here and reads the QR code on the PC");
  });

  document.querySelectorAll("[data-pc]").forEach(function (card) {
    card.addEventListener("click", function () {
      if (card.dataset.pc === "windows") {
        toast("Windows 11 (Taha) is offline");
        return;
      }
      // Saved PC: reconnect with the stored token, no code needed
      send({ t: "auth", token: "…", device: "Pixel 7" });
      setTimeout(function () {
        send({ t: "authOk", pc: "Fedora" }, true);
        toast("Connected to Fedora");
      }, 250);
    });
  });

  document.querySelectorAll("[data-remove]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      toast("Removed Fedora (Youness) from saved PCs");
    });
  });

  /* =====================================================================
     6. Slides tab: clicker, timer, black screen, laser pointer
     ===================================================================== */

  let seconds = 0, timer = null;
  function showTimer() {
    const m = String(Math.floor(seconds / 60)).padStart(2, "0");
    const s = String(seconds % 60).padStart(2, "0");
    $("appTimer").textContent = m + ":" + s;
  }

  function setBlack(on) {
    slide.classList.toggle("is-black", on);
    $("appBlack").classList.toggle("is-on", on);
  }

  $("appNext").addEventListener("click", function () { send({ t: "slide", cmd: "next" }); showSlide(slideIndex + 1); });
  $("appPrev").addEventListener("click", function () { send({ t: "slide", cmd: "prev" }); showSlide(slideIndex - 1); });
  $("appStart").addEventListener("click", function () {
    send({ t: "slide", cmd: "start" });
    showSlide(0);
    setBlack(false);
    seconds = 0;
    showTimer();
    clearInterval(timer);
    timer = setInterval(function () { seconds++; showTimer(); }, 1000);
  });
  $("appBlack").addEventListener("click", function () {
    send({ t: "slide", cmd: "black" });
    setBlack(!slide.classList.contains("is-black"));
  });
  $("appEnd").addEventListener("click", function () {
    send({ t: "slide", cmd: "end" });
    setBlack(false);
    clearInterval(timer);
  });

  // Laser pointer: hold the button and move. On a computer the mouse stands in for the gyroscope.
  const laser = $("appLaser");
  let lasering = false, laserX = 0, laserY = 0, ptrDx = 0, ptrDy = 0;
  laser.addEventListener("pointerdown", function (e) {
    lasering = true;
    laserX = e.clientX;
    laserY = e.clientY;
    laser.setPointerCapture(e.pointerId);
    laser.classList.add("is-on");
    laser.textContent = "Pointer on: move while holding";
    cursor.classList.add("is-laser");
  });
  laser.addEventListener("pointermove", function (e) {
    if (!lasering) return;
    const dx = (e.clientX - laserX) * 2.2, dy = (e.clientY - laserY) * 2.2;
    laserX = e.clientX;
    laserY = e.clientY;
    cx += dx;
    cy += dy;
    ptrDx += dx;
    ptrDy += dy;
    placeCursor();
  });
  function endLaser() {
    if (!lasering) return;
    lasering = false;
    laser.classList.remove("is-on");
    laser.textContent = "Hold to use laser pointer (gyro)";
    cursor.classList.remove("is-laser");
  }
  laser.addEventListener("pointerup", endLaser);
  laser.addEventListener("pointercancel", endLaser);
  setInterval(function () {
    if (!lasering || (Math.round(ptrDx) === 0 && Math.round(ptrDy) === 0)) return;
    send({ t: "ptr", dx: Math.round(ptrDx), dy: Math.round(ptrDy) });
    ptrDx = 0;
    ptrDy = 0;
  }, 140);

  /* =====================================================================
     7. Media tab: volume, media keys, settings
     ===================================================================== */

  let volume = 60, muted = false;
  function showVolume() {
    $("appVolumeText").textContent = muted ? "Muted" : volume + "%";
    $("appVolumeBar").style.width = (muted ? 0 : volume) + "%";
    $("appMute").classList.toggle("is-on", muted);
  }

  const MEDIA_LABELS = { playPause: "Play / Pause", next: "Next track", prev: "Previous track" };
  document.querySelectorAll("[data-media]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      const cmd = btn.dataset.media;
      send({ t: "media", cmd: cmd });

      if (MEDIA_LABELS[cmd]) {
        showOsd(MEDIA_LABELS[cmd]);
        return;
      }
      if (cmd === "volUp") { volume = Math.min(100, volume + 5); muted = false; }
      if (cmd === "volDown") { volume = Math.max(0, volume - 5); muted = false; }
      if (cmd === "mute") muted = !muted;

      // The PC answers with its real volume; the phone only shows what the PC says
      setTimeout(function () {
        send({ t: "state", volume: volume, muted: muted }, true);
        showVolume();
      }, 120);
      showOsd(muted ? "Muted" : "Volume " + volume + "%", muted ? 0 : volume);
    });
  });

  function setOnOff(el, on) {
    el.textContent = on ? "On" : "Off";
    el.classList.toggle("is-on", on);
  }

  document.querySelectorAll("[data-setting]").forEach(function (row) {
    row.addEventListener("click", function () {
      const name = row.dataset.setting;
      if (name === "speed") {
        settings.speed = (settings.speed + 1) % SPEEDS.length;
        $("setSpeed").textContent = SPEEDS[settings.speed].name;
        toast("Cursor speed: " + SPEEDS[settings.speed].name + ". Try the trackpad");
      } else if (name === "natural") {
        settings.natural = !settings.natural;
        setOnOff($("setNatural"), settings.natural);
        toast("The scroll strip direction flipped");
      } else {
        settings.keep = !settings.keep;
        setOnOff($("setKeep"), settings.keep);
        toast(settings.keep ? "Stays connected with the screen off" : "Disconnects when the screen turns off");
      }
    });
  });

  /* =====================================================================
     8. Heartbeat and autoplay
     ===================================================================== */

  // Like the app's ping every few seconds, which also measures the delay shown in the badge
  let pingId = 1;
  setInterval(function () {
    if (document.hidden || dragging || lasering) return;
    const id = pingId++;
    send({ t: "ping", id: id });
    const ms = 8 + Math.round(Math.random() * 9);
    setTimeout(function () { send({ t: "pong", id: id }, true); $("latency").textContent = ms; }, 250);
  }, 5000);

  // Until the visitor touches the phone, the cursor moves to "Next" and clicks it
  let autoplayTimer = null;
  let autoplayOn = !reduceMotion;

  function stopAutoplay() {
    autoplayOn = false;
    clearTimeout(autoplayTimer);
  }

  function glideTo(tx, ty, done) {
    const fx = cx, fy = cy, t0 = performance.now(), duration = 900;
    let lastSentX = fx, lastSentY = fy, frames = 0;
    (function frame(now) {
      if (!autoplayOn) return;
      const p = Math.min(1, (now - t0) / duration);
      const ease = p < 0.5 ? 2 * p * p : 1 - Math.pow(-2 * p + 2, 2) / 2;
      cx = fx + (tx - fx) * ease;
      cy = fy + (ty - fy) * ease;
      placeCursor();
      // Log a "move" every 12 frames (~200 ms) so the message strip stays readable
      if (++frames % 12 === 0 || p === 1) {
        const dx = Math.round((cx - lastSentX) / speed()), dy = Math.round((cy - lastSentY) / speed());
        if (dx || dy) send({ t: "move", dx: dx, dy: dy });
        lastSentX = cx;
        lastSentY = cy;
      }
      if (p < 1) requestAnimationFrame(frame); else done();
    })(performance.now());
  }

  function autoplayStep() {
    if (!autoplayOn) return;
    const s = screen.getBoundingClientRect();
    const next = pcButtons[1].getBoundingClientRect();
    glideTo(next.left - s.left + next.width / 2, next.top - s.top + next.height / 2, function () {
      autoplayTimer = setTimeout(function () {
        if (!autoplayOn) return;
        leftClick(1);
        autoplayTimer = setTimeout(function () {
          if (!autoplayOn) return;
          glideTo(s.width * (0.25 + Math.random() * 0.3), s.height * (0.3 + Math.random() * 0.25), function () {
            autoplayTimer = setTimeout(autoplayStep, 900);
          });
        }, 700);
      }, 350);
    });
  }

  // Start: pairing handshake in the strip, cursor in the middle
  send({ t: "auth", code: "482913", device: "Pixel 7" });
  send({ t: "pairRequest" }, true);
  send({ t: "paired", token: "…", pc: "Fedora" }, true);
  send({ t: "state", volume: 60, muted: false }, true);

  const r0 = screen.getBoundingClientRect();
  cx = r0.width * 0.45;
  cy = r0.height * 0.4;
  placeCursor();
  showSlide(0);
  showVolume();
  window.addEventListener("resize", placeCursor);

  if (autoplayOn) {
    // Only play when the demo is visible, so it does not run for nothing
    new IntersectionObserver(function (entries, observer) {
      if (entries[0].isIntersecting) {
        observer.disconnect();
        autoplayTimer = setTimeout(autoplayStep, 600);
      }
    }, { threshold: 0.4 }).observe(screen);
  }

  /* =====================================================================
     9. Top bar menu on phones (hamburger)
     ===================================================================== */

  const burger = $("burger");
  const links = $("topLinks");
  function setMenu(open) {
    links.classList.toggle("is-open", open);
    burger.setAttribute("aria-expanded", String(open));
  }
  burger.addEventListener("click", function () { setMenu(!links.classList.contains("is-open")); });
  links.addEventListener("click", function (e) { if (e.target.closest("a")) setMenu(false); });
  document.addEventListener("keydown", function (e) { if (e.key === "Escape") setMenu(false); });

  /* =====================================================================
     10. Screens: click a screen to zoom, arrows to browse
     ===================================================================== */

  const zoomables = Array.from(document.querySelectorAll(".zoom"));
  const box = $("lightbox");
  let zoomIndex = 0;

  function showZoom(index) {
    zoomIndex = (index + zoomables.length) % zoomables.length;
    const item = zoomables[zoomIndex];
    const img = item.querySelector("img");
    $("lightboxImg").src = img.src;
    $("lightboxImg").alt = img.alt;
    $("lightboxCaption").textContent = item.dataset.caption;
  }

  zoomables.forEach(function (item, i) {
    item.addEventListener("click", function () {
      showZoom(i);
      box.showModal();
    });
  });
  $("lightboxClose").addEventListener("click", function () { box.close(); });
  $("lightboxPrev").addEventListener("click", function () { showZoom(zoomIndex - 1); });
  $("lightboxNext").addEventListener("click", function () { showZoom(zoomIndex + 1); });
  // A click on the dark background (not on the picture or the buttons) closes the zoom
  box.addEventListener("click", function (e) { if (e.target === box) box.close(); });
  box.addEventListener("keydown", function (e) {
    if (e.key === "ArrowRight") showZoom(zoomIndex + 1);
    if (e.key === "ArrowLeft") showZoom(zoomIndex - 1);
  });

  /* =====================================================================
     11. GitHub: stars, forks and contributors (public API, no token)
     ===================================================================== */

  const REPO = "SBAI-Youness/FarNDone";
  const CACHE_KEY = "farndone-github-v2";
  const CACHE_MINUTES = 10; // the public API allows 60 requests per hour per visitor

  function setStat(name, value) {
    document.querySelectorAll('[data-stat="' + name + '"]').forEach(function (el) { el.textContent = value; });
  }

  function render(data) {
    setStat("stars", "★ " + data.stars);
    setStat("stars-number", data.stars);
    setStat("forks", data.forks);
    setStat("contributors", data.people.length);

    const list = $("contributors");
    list.innerHTML = "";
    data.people.forEach(function (p) {
      const li = document.createElement("li");
      li.className = "person";
      const a = document.createElement("a");
      a.href = p.url;
      a.target = "_blank";
      a.rel = "noopener";
      const img = document.createElement("img");
      img.src = p.avatar;
      img.alt = "";
      img.width = 48;
      img.height = 48;
      img.loading = "lazy";
      const text = document.createElement("span");
      const name = document.createElement("b");
      name.textContent = p.login;
      const small = document.createElement("small");
      small.textContent = "github.com/" + p.login;
      text.append(name, small);
      a.append(img, text);
      li.appendChild(a);
      list.appendChild(li);
    });
  }

  function loadGithub() {
    try {
      const cached = JSON.parse(sessionStorage.getItem(CACHE_KEY) || "null");
      if (cached && Date.now() - cached.time < CACHE_MINUTES * 60000) { render(cached.data); return; }
    } catch (e) { /* no cache, fetch below */ }

    Promise.all([
      fetch("https://api.github.com/repos/" + REPO).then(function (r) { if (!r.ok) throw r; return r.json(); }),
      fetch("https://api.github.com/repos/" + REPO + "/contributors").then(function (r) { if (!r.ok) throw r; return r.json(); })
    ]).then(function (results) {
      const people = results[1]
        .filter(function (c) { return c.type === "User"; })   // hide bots
        .map(function (c) { return { login: c.login, url: c.html_url, avatar: c.avatar_url + "&s=96" }; });
      const data = { stars: results[0].stargazers_count, forks: results[0].forks_count, people: people };
      render(data);
      try { sessionStorage.setItem(CACHE_KEY, JSON.stringify({ time: Date.now(), data: data })); } catch (e) { /* ignore */ }
    }).catch(function () {
      // Offline or rate-limited: keep the contributors written in the HTML
      setStat("contributors", document.querySelectorAll("#contributors .person").length);
    });
  }

  loadGithub();
})();
