(function () {
  "use strict";

  async function whoami() {
    return window.TSU.api.get("api/auth/whoami.ashx");
  }

  async function requireActive() {
    const data = await whoami();
    const user = data.user;
    if (!user || user.accessStatus !== "active") {
      window.location.replace("access-pending.html");
      return null;
    }
    window.TSU.ui.setAdminLinks(user);
    window.TSU.ui.renderUserMeta(user);
    return user;
  }

  async function requireAdmin() {
    const user = await requireActive();
    if (!user) return null;
    if (!user.isAdmin) {
      window.location.replace("section-dashboard.html");
      return null;
    }
    return user;
  }

  window.TSU = window.TSU || {};
  window.TSU.auth = { whoami, requireActive, requireAdmin };
}());
