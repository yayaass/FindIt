// FindIt front-end behaviour: small, dependency-free helpers.
(function () {
  "use strict";

  // Mobile sidebar
  const sidebar = document.getElementById("fiSidebar");
  const backdrop = document.getElementById("fiBackdrop");
  document.querySelectorAll("[data-fi-menu]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      sidebar && sidebar.classList.toggle("open");
      backdrop && backdrop.classList.toggle("open");
    });
  });
  backdrop && backdrop.addEventListener("click", function () {
    sidebar.classList.remove("open");
    backdrop.classList.remove("open");
  });

  // Press "/" to jump to the search box
  document.addEventListener("keydown", function (e) {
    const tag = (e.target.tagName || "").toLowerCase();
    if (e.key === "/" && tag !== "input" && tag !== "textarea" && tag !== "select") {
      const box = document.getElementById("fiTopSearch");
      if (box) { e.preventDefault(); box.focus(); }
    }
  });

  // Toasts disappear by themselves
  document.querySelectorAll(".fi-toast").forEach(function (toast) {
    const close = function () { toast.classList.add("hide"); setTimeout(function () { toast.remove(); }, 320); };
    const btn = toast.querySelector("button");
    btn && btn.addEventListener("click", close);
    setTimeout(close, 6500);
  });

  // Confirmation for important actions: <form data-confirm="...">
  document.querySelectorAll("form[data-confirm]").forEach(function (form) {
    form.addEventListener("submit", function (e) {
      if (!window.confirm(form.getAttribute("data-confirm"))) { e.preventDefault(); }
    });
  });

  // Photo drop zone with live preview
  document.querySelectorAll("[data-fi-drop]").forEach(function (zone) {
    const input = zone.querySelector("input[type=file]");
    const preview = zone.querySelector("img.preview");
    const clear = zone.querySelector(".fi-drop-clear");
    const label = zone.querySelector("[data-fi-drop-label]");
    const maxBytes = parseInt(zone.getAttribute("data-max-bytes") || "0", 10);

    function show(file) {
      if (!file) { preview.hidden = true; clear.hidden = true; return; }
      if (maxBytes && file.size > maxBytes) {
        label.textContent = "This photo is " + (file.size / 1048576).toFixed(1) + " MB. The limit is " + (maxBytes / 1048576) + " MB.";
        label.classList.add("text-danger");
        input.value = "";
        return;
      }
      label.classList.remove("text-danger");
      const reader = new FileReader();
      reader.onload = function (ev) { preview.src = ev.target.result; preview.hidden = false; clear.hidden = false; };
      reader.readAsDataURL(file);
    }

    input.addEventListener("change", function () { show(input.files[0]); });
    ["dragenter", "dragover"].forEach(function (n) { zone.addEventListener(n, function () { zone.classList.add("drag"); }); });
    ["dragleave", "drop"].forEach(function (n) { zone.addEventListener(n, function () { zone.classList.remove("drag"); }); });
    clear && clear.addEventListener("click", function (e) {
      e.preventDefault(); e.stopPropagation(); input.value = ""; show(null);
    });
  });

  // Character counters: <textarea data-fi-count="1000">
  document.querySelectorAll("[data-fi-count]").forEach(function (area) {
    const max = parseInt(area.getAttribute("data-fi-count"), 10);
    const out = document.createElement("div");
    out.className = "fi-hint justify-content-end";
    area.after(out);
    const update = function () { out.textContent = area.value.length + " / " + max; };
    area.addEventListener("input", update);
    update();
  });

  // Demo accounts on the login page only fill the form; the user still presses Sign in
  document.querySelectorAll("[data-fi-demo]").forEach(function (btn) {
    btn.addEventListener("click", function () {
      const email = document.getElementById("Email");
      const password = document.getElementById("Password");
      if (email && password) {
        email.value = btn.getAttribute("data-email");
        password.value = btn.getAttribute("data-password");
        const submit = document.querySelector("#fiLoginForm button[type=submit]");
        if (submit) { submit.focus(); }
      }
    });
  });
})();
