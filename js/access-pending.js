(async function () {
  "use strict";

  const $ = (selector) => document.querySelector(selector);

  async function load() {
    try {
      const data = await window.TSU.api.get("api/auth/whoami.ashx");
      const user = data.user;
      $("[data-display-name]").textContent = user.displayName || "Unknown";
      $("[data-windows-user]").textContent = user.windowsUserName || "Unknown";
      $("[data-account-status]").textContent = labelStatus(user);
      $("[data-section]").textContent = user.sectionCode || "Not Assigned";
      $("[data-access-pill]").textContent = labelStatus(user);

      if (user.accessStatus === "active") {
        window.location.replace("section-dashboard.html");
      }
    } catch (error) {
      window.TSU.ui.setMessage(error.message, "error");
    }
  }

  function labelStatus(user) {
    if (!user) return "Unknown";
    if (!user.isActive) return "Pending Activation";
    if (!user.sectionCode) return "Pending Section Assignment";
    return "Active";
  }

  $("[data-check-access]").addEventListener("click", load);
  await load();
}());
