// Audriva UI layer: navigation, scroll UI, copy buttons, scroll story steps,
// Signal lab controls and the 2D oscilloscope. The 3D scene lives in scene.js.
(() => {
  "use strict";

  const root = document.documentElement;
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
  const $ = (selector, scope = document) => scope.querySelector(selector);
  const $$ = (selector, scope = document) => Array.from(scope.querySelectorAll(selector));
  const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

  const ui = (window.AudrivaUI = window.AudrivaUI || {
    step: 0,
    gain: 1,
    muted: false,
    gainPercent: 100,
    capturePercent: 90,
    headroomPercent: 10,
    reducedMotion: reduceMotion.matches,
    motionPaused: false
  });
  if (typeof ui.motionPaused !== "boolean") ui.motionPaused = false;

  const motionOff = () => reduceMotion.matches || ui.motionPaused === true;

  /* ---------------------------------------------------------------------
     Mobile menu
     --------------------------------------------------------------------- */
  const menuButton = $("#menu-toggle");
  const mobileMenu = $("#mobile-menu");
  const menuLabel = menuButton ? $(".sr-only", menuButton) : null;

  function setMenu(open) {
    if (!menuButton || !mobileMenu) return;
    menuButton.setAttribute("aria-expanded", String(open));
    mobileMenu.hidden = !open;
    if (menuLabel) menuLabel.textContent = open ? "Close menu" : "Open menu";
  }

  if (menuButton && mobileMenu) {
    menuButton.addEventListener("click", () => {
      setMenu(menuButton.getAttribute("aria-expanded") !== "true");
    });
    mobileMenu.addEventListener("click", (event) => {
      if (event.target instanceof Element && event.target.closest("a")) setMenu(false);
    });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && menuButton.getAttribute("aria-expanded") === "true") {
        setMenu(false);
        menuButton.focus();
      }
    });
    const wide = window.matchMedia("(min-width: 1121px)");
    const onWide = (event) => {
      if (event.matches) setMenu(false);
    };
    if (typeof wide.addEventListener === "function") wide.addEventListener("change", onWide);
    else if (typeof wide.addListener === "function") wide.addListener(onWide);
  }

  /* ---------------------------------------------------------------------
     Copy buttons
     --------------------------------------------------------------------- */
  async function copyText(text) {
    if (navigator.clipboard && window.isSecureContext) {
      await navigator.clipboard.writeText(text);
      return;
    }
    const area = document.createElement("textarea");
    area.value = text;
    area.setAttribute("readonly", "");
    area.style.position = "fixed";
    area.style.opacity = "0";
    document.body.appendChild(area);
    area.select();
    let ok = false;
    try {
      ok = document.execCommand("copy");
    } finally {
      area.remove();
    }
    if (!ok) throw new Error("copy failed");
  }

  $$("[data-copy-target]").forEach((button) => {
    const target = document.getElementById(button.dataset.copyTarget);
    if (!target) return;
    const originalAria = button.getAttribute("aria-label") || "Copy";
    const originalText = button.textContent || "Copy";
    button.hidden = false;
    let resetTimer = 0;

    button.addEventListener("click", async () => {
      try {
        await copyText(target.textContent.trim());
        button.textContent = "Copied";
        button.classList.add("copied");
        button.setAttribute("aria-label", "Copied");
      } catch {
        button.textContent = "Select & copy";
        button.setAttribute("aria-label", "Copy failed. Select the command and copy it manually.");
      }
      window.clearTimeout(resetTimer);
      resetTimer = window.setTimeout(() => {
        button.textContent = originalText;
        button.classList.remove("copied");
        button.setAttribute("aria-label", originalAria);
      }, 1900);
    });
  });

  /* ---------------------------------------------------------------------
     Reveal on scroll
     --------------------------------------------------------------------- */
  const revealElements = $$("[data-reveal]");
  let revealObserver = null;

  function revealAll() {
    revealElements.forEach((element) => element.classList.add("is-visible"));
  }

  function revealInView() {
    revealElements.forEach((element) => {
      const rect = element.getBoundingClientRect();
      if (rect.top < window.innerHeight * 0.96 && rect.bottom > 0) element.classList.add("is-visible");
    });
  }

  if ("IntersectionObserver" in window && !reduceMotion.matches) {
    revealObserver = new IntersectionObserver(
      (entries, observer) => {
        entries.forEach((entry) => {
          if (entry.isIntersecting) {
            entry.target.classList.add("is-visible");
            observer.unobserve(entry.target);
          }
        });
      },
      { rootMargin: "0px 0px -7% 0px", threshold: 0.08 }
    );
    revealElements.forEach((element) => revealObserver.observe(element));
  } else {
    revealAll();
  }

  // Reveal CSS only applies once this class exists, so a script failure cannot hide content.
  root.classList.add("js");

  if (revealObserver) {
    window.setTimeout(revealInView, 900);
    window.setTimeout(revealAll, 4000);
  }

  const onMotionPreference = () => {
    ui.reducedMotion = reduceMotion.matches;
    if (reduceMotion.matches) revealAll();
  };
  if (typeof reduceMotion.addEventListener === "function") reduceMotion.addEventListener("change", onMotionPreference);
  else if (typeof reduceMotion.addListener === "function") reduceMotion.addListener(onMotionPreference);

  /* ---------------------------------------------------------------------
     Header state + scroll progress + active step
     --------------------------------------------------------------------- */
  const header = $(".site-header");
  const progressBar = $("#scroll-progress-bar");
  const steps = $$("#steps .step");
  const hudStep = $("#how-hud-step");
  const hudDesc = $("#how-hud-desc");
  const howMeter = $(".how-meter");
  const howSection = $("#how-it-works");
  let activeStep = -1;

  function setActiveStep(index) {
    const next = clamp(index, 0, Math.max(0, steps.length - 1));
    if (next === activeStep || steps.length === 0) return;
    activeStep = next;
    ui.step = next;
    steps.forEach((step, i) => {
      const isActive = i === next;
      step.classList.toggle("is-active", isActive);
      if (isActive) step.setAttribute("aria-current", "step");
      else step.removeAttribute("aria-current");
    });
    const current = steps[next];
    if (current) {
      if (hudStep) hudStep.textContent = current.dataset.hudLabel || "";
      if (hudDesc) hudDesc.textContent = current.dataset.hudDesc || "";
    }
    if (howMeter) howMeter.dataset.active = String(next);
  }

  function updateActiveStep() {
    if (!steps.length || !howSection) return;
    const viewportMid = window.innerHeight * 0.5;
    const sectionRect = howSection.getBoundingClientRect();

    if (sectionRect.top > window.innerHeight * 0.72) {
      setActiveStep(0);
      return;
    }
    if (sectionRect.bottom < window.innerHeight * 0.28) {
      setActiveStep(steps.length - 1);
      return;
    }

    let nearest = 0;
    let nearestDistance = Infinity;
    steps.forEach((step, i) => {
      const rect = step.getBoundingClientRect();
      const distance = Math.abs(rect.top + rect.height / 2 - viewportMid);
      if (distance < nearestDistance) {
        nearestDistance = distance;
        nearest = i;
      }
    });
    setActiveStep(nearest);
  }

  function updateScrollUI() {
    const y = window.scrollY || document.documentElement.scrollTop || 0;
    if (header) header.classList.toggle("is-scrolled", y > 16);
    if (progressBar) {
      const max = Math.max(1, document.documentElement.scrollHeight - window.innerHeight);
      progressBar.style.transform = `scaleX(${clamp(y / max, 0, 1).toFixed(4)})`;
    }
    updateActiveStep();
  }

  let scrollTicking = false;
  function requestScrollUI() {
    if (scrollTicking) return;
    scrollTicking = true;
    window.requestAnimationFrame(() => {
      scrollTicking = false;
      updateScrollUI();
    });
  }

  window.addEventListener("scroll", requestScrollUI, { passive: true });
  window.addEventListener("resize", requestScrollUI, { passive: true });
  window.addEventListener("load", requestScrollUI);

  /* ---------------------------------------------------------------------
     Signal lab controls + 2D scope
     --------------------------------------------------------------------- */
  const labConsole = $("#lab-console");
  const gainInput = $("#gain");
  const gainOut = $("#gain-out");
  const captureOut = $("#capture-out");
  const headroomOut = $("#headroom-out");
  const stateOut = $("#state-out");
  const muteToggle = $("#mute-toggle");
  const scope = $("#scope");
  const scopeWrap = $(".scope-wrap");
  const scopeCtx = scope && scope.getContext ? scope.getContext("2d") : null;

  let scopeWidth = 0;
  let scopeHeight = 0;
  let scopeDpr = 1;
  let scopeVisible = false;
  let scopeRaf = 0;
  let scopeLast = 0;
  let scopeTime = 0;

  function drawScope(time = 0) {
    if (!scopeCtx || !scope || scopeWidth < 2 || scopeHeight < 2) return;
    const ctx = scopeCtx;
    const w = scopeWidth;
    const h = scopeHeight;
    const cy = h * 0.52;
    const muted = ui.muted;
    const level = clamp(ui.gain, 0, 1) * 0.9;

    ctx.setTransform(scopeDpr, 0, 0, scopeDpr, 0, 0);
    ctx.clearRect(0, 0, w, h);

    // Faint oscilloscope grid.
    ctx.lineWidth = 1;
    ctx.strokeStyle = "rgba(148, 184, 216, 0.09)";
    ctx.beginPath();
    for (let gx = 1; gx < 8; gx++) {
      const x = Math.round((w * gx) / 8) + 0.5;
      ctx.moveTo(x, 6);
      ctx.lineTo(x, h - 6);
    }
    ctx.moveTo(0, Math.round(cy) + 0.5);
    ctx.lineTo(w, Math.round(cy) + 0.5);
    ctx.stroke();

    // PC audio bed: always present, untouched by the controls.
    ctx.lineWidth = 1.25;
    ctx.strokeStyle = "rgba(226, 177, 95, 0.62)";
    ctx.beginPath();
    for (let x = 0; x <= w; x += 3) {
      const u = x / Math.max(1, w);
      const env = Math.pow(Math.sin(Math.PI * u), 0.7);
      const y =
        cy +
        (Math.sin(u * 28 + time * 1.25) * 3.4 + Math.sin(u * 12 - time * 0.8) * 2.6) * env;
      if (x === 0) ctx.moveTo(x, y);
      else ctx.lineTo(x, y);
    }
    ctx.stroke();

    // Phone stream: amplitude maps to the 0-90% capture range; muted flattens it.
    const amplitude = muted ? 0 : (3 + level * 34) * (h / 92);
    ctx.save();
    ctx.lineWidth = 2;
    ctx.lineJoin = "round";
    ctx.lineCap = "round";
    ctx.strokeStyle = muted ? "rgba(143, 216, 242, 0.3)" : "rgba(143, 216, 242, 0.96)";
    ctx.shadowColor = "rgba(143, 216, 242, 0.72)";
    ctx.shadowBlur = muted ? 0 : 12;
    ctx.setLineDash(muted ? [3, 6] : []);
    ctx.beginPath();
    for (let x = 0; x <= w; x += 2) {
      const u = x / Math.max(1, w);
      const env = Math.pow(Math.sin(Math.PI * u), 0.55);
      const phase = time * (0.7 + level * 0.9);
      const y = muted
        ? cy
        : cy +
          (Math.sin(u * 44 - phase * 4.6) * 0.55 +
            Math.sin(u * 19 + phase * 2.4) * 0.3 +
            Math.sin(u * 77 - phase * 6.2) * 0.15) *
            amplitude *
            env;
      if (x === 0) ctx.moveTo(x, y);
      else ctx.lineTo(x, y);
    }
    ctx.stroke();
    ctx.restore();

    if (muted) {
      ctx.font = '500 10px "JetBrains Mono", Consolas, monospace';
      ctx.fillStyle = "rgba(226, 177, 95, 0.9)";
      ctx.textBaseline = "top";
      ctx.fillText("PHONE STREAM MUTED", 12, 10);
    }
  }

  function resizeScope() {
    if (!scope) return;
    const rect = scope.getBoundingClientRect();
    if (rect.width < 2 || rect.height < 2) return;
    scopeDpr = Math.min(window.devicePixelRatio || 1, 2);
    scopeWidth = rect.width;
    scopeHeight = rect.height;
    scope.width = Math.round(scopeWidth * scopeDpr);
    scope.height = Math.round(scopeHeight * scopeDpr);
    drawScope(motionOff() ? 0 : scopeTime);
  }

  function scopeTick(timestamp) {
    scopeRaf = 0;
    if (!scopeVisible || document.hidden || motionOff()) return;
    const dt = Math.min(0.05, (timestamp - (scopeLast || timestamp)) / 1000);
    scopeLast = timestamp;
    scopeTime += dt;
    drawScope(scopeTime);
    scopeRaf = window.requestAnimationFrame(scopeTick);
  }

  function kickScope() {
    if (!scopeVisible || document.hidden) return;
    if (motionOff()) {
      drawScope(0);
      return;
    }
    if (!scopeRaf) {
      scopeLast = 0;
      scopeRaf = window.requestAnimationFrame(scopeTick);
    }
  }

  function updateLabUI() {
    if (!gainInput || !muteToggle) return;
    const gain = clamp(parseInt(gainInput.value, 10) || 0, 0, 100);
    const muted = muteToggle.getAttribute("aria-pressed") === "true";
    const capture = Math.round(gain * 0.9);
    const headroom = 100 - capture;

    if (gainOut) gainOut.textContent = `${gain}%`;
    if (captureOut) captureOut.textContent = `${capture}%`;
    if (headroomOut) headroomOut.textContent = `${headroom}%`;
    if (stateOut) stateOut.textContent = muted ? "Muted" : "Live";
    gainInput.style.setProperty("--fill", `${gain}%`);
    gainInput.setAttribute("aria-valuetext", `Input gain ${gain}%, ${capture}% of Windows capture input, ${headroom}% headroom`);
    muteToggle.textContent = muted ? "Unmute phone stream" : "Mute phone stream";
    if (labConsole) labConsole.classList.toggle("is-muted", muted);

    ui.gainPercent = gain;
    ui.capturePercent = capture;
    ui.headroomPercent = headroom;
    ui.gain = gain / 100;
    ui.muted = muted;

    drawScope(motionOff() ? 0 : scopeTime);
  }

  if (gainInput && muteToggle) {
    gainInput.addEventListener("input", updateLabUI);
    muteToggle.addEventListener("click", () => {
      const next = muteToggle.getAttribute("aria-pressed") !== "true";
      muteToggle.setAttribute("aria-pressed", String(next));
      updateLabUI();
    });
    updateLabUI();
  }

  if (scope && scopeCtx && "IntersectionObserver" in window) {
    const scopeObserver = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          scopeVisible = entry.isIntersecting;
          if (scopeVisible) kickScope();
        });
      },
      { threshold: 0.05 }
    );
    scopeObserver.observe(scope);
  } else if (scope && scopeCtx) {
    scopeVisible = true;
    kickScope();
  }

  if (scope) {
    if (typeof ResizeObserver === "function") {
      const scopeResize = new ResizeObserver(() => resizeScope());
      scopeResize.observe(scope);
    }
    window.addEventListener("resize", resizeScope, { passive: true });
    resizeScope();
  }

  document.addEventListener("visibilitychange", () => {
    if (!document.hidden) kickScope();
  });

  /* ---------------------------------------------------------------------
     In-page motion toggle (pauses ambient CSS, the 2D scope and the 3D stage)
     --------------------------------------------------------------------- */
  const motionToggle = $("#motion-toggle");

  function applyMotionPaused(paused) {
    ui.motionPaused = Boolean(paused);
    root.classList.toggle("motion-paused", ui.motionPaused);
    if (motionToggle) {
      motionToggle.setAttribute("aria-pressed", String(ui.motionPaused));
      motionToggle.textContent = ui.motionPaused ? "Resume motion" : "Pause motion";
    }
    window.dispatchEvent(new CustomEvent("audriva:motion"));
    if (motionOff()) drawScope(0);
    else kickScope();
  }

  if (motionToggle) {
    motionToggle.addEventListener("click", () => {
      applyMotionPaused(motionToggle.getAttribute("aria-pressed") !== "true");
    });
  }

  if (typeof reduceMotion.addEventListener === "function") {
    reduceMotion.addEventListener("change", () => {
      if (motionOff()) drawScope(0);
      else kickScope();
    });
  }

  // Initial paint.
  root.classList.remove("no-js");
  updateScrollUI();
  if (document.fonts && document.fonts.ready) {
    document.fonts.ready.then(() => {
      requestScrollUI();
      resizeScope();
    });
  }
})();
