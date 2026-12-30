// Copy-to-clipboard buttons for install and build commands.
// Everything else on the page works without JavaScript.
(() => {
  const buttons = document.querySelectorAll("[data-copy-target]");

  const copyText = async (text) => {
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
    if (!ok) {
      throw new Error("copy failed");
    }
  };

  buttons.forEach((button) => {
    const target = document.getElementById(button.dataset.copyTarget);
    if (!target) {
      return;
    }

    const originalLabel = button.getAttribute("aria-label") || "Copy";
    button.hidden = false;

    button.addEventListener("click", async () => {
      try {
        await copyText(target.textContent.trim());
        button.textContent = "Copied";
        button.classList.add("copied");
        button.setAttribute("aria-label", "Copied");
      } catch {
        button.textContent = "Press Ctrl+C";
        button.setAttribute("aria-label", "Copy failed. Select the command and copy it manually.");
      }

      window.setTimeout(() => {
        button.textContent = "Copy";
        button.classList.remove("copied");
        button.setAttribute("aria-label", originalLabel);
      }, 1800);
    });
  });
})();
