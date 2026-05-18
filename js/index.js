(async function () {
  "use strict";

  try {
    const data = await window.TSU.api.get("api/auth/route.ashx");
    window.location.replace(data.target || "access-pending.html");
  } catch (error) {
    window.TSU = window.TSU || {};
    const box = document.querySelector("[data-message]");
    if (box) {
      box.hidden = false;
      box.textContent = error.message;
      box.className = "message error";
    }
  }
}());
