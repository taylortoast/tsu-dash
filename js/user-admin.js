(async function () {
  "use strict";

  const state = {
    users: [],
    sections: [],
    selectedUserId: null,
    filter: "all",
    search: ""
  };

  const q = (selector) => document.querySelector(selector);

  async function init() {
    const user = await window.TSU.auth.requireAdmin();
    if (!user) return;
    window.TSU.ui.renderUserMeta(user, "CAC-authenticated users");
    bindEvents();
    await loadUsers();
  }

  function bindEvents() {
    q("[data-search]").addEventListener("input", (event) => {
      state.search = event.target.value.toLowerCase();
      renderUsers();
    });

    document.querySelectorAll("[data-filter]").forEach((button) => {
      button.addEventListener("click", () => {
        state.filter = button.dataset.filter;
        document.querySelectorAll("[data-filter]").forEach((node) => node.classList.toggle("active", node === button));
        renderUsers();
      });
    });

    q("[data-save-user]").addEventListener("click", saveUser);
    q("[data-activate-user]").addEventListener("click", () => setStatus(true));
    q("[data-deactivate-user]").addEventListener("click", () => setStatus(false));
    q("[data-delete-user]").addEventListener("click", deleteUser);
  }

  async function loadUsers() {
    try {
      const data = await window.TSU.api.get("api/users/list.ashx");
      state.users = data.users || [];
      state.sections = data.sections || [];
      renderSectionOptions();
      renderUsers();
      if (state.selectedUserId) {
        const selected = state.users.find((user) => user.userId === state.selectedUserId);
        selected ? selectUser(selected) : clearSelection();
      }
    } catch (error) {
      window.TSU.ui.setMessage(error.message, "error");
    }
  }

  function renderSectionOptions() {
    const select = q("[data-section-select]");
    select.innerHTML = "";
    const blank = document.createElement("option");
    blank.value = "";
    blank.textContent = "Not Assigned";
    select.appendChild(blank);
    state.sections.forEach((section) => {
      const option = document.createElement("option");
      option.value = section.sectionCode;
      option.textContent = section.sectionCode;
      select.appendChild(option);
    });
  }

  function renderUsers() {
    const list = q("[data-user-list]");
    list.innerHTML = "";
    const users = state.users.filter(matchesFilter);
    if (!users.length) {
      list.appendChild(window.TSU.ui.el("div", "empty-state", "No users match the current filters"));
      return;
    }

    users.forEach((user) => {
      const row = window.TSU.ui.el("article", "row-card");
      row.classList.toggle("selected", user.userId === state.selectedUserId);
      const top = window.TSU.ui.el("div", "row-top");
      top.appendChild(window.TSU.ui.el("h3", "name", user.displayName || user.windowsUserName));
      top.appendChild(window.TSU.ui.badge(user.isActive ? "Active" : "Inactive", user.isActive ? "active-badge" : "inactive-badge"));
      row.appendChild(top);
      row.appendChild(window.TSU.ui.el("p", "identity", user.windowsUserName));
      const badges = window.TSU.ui.el("div", "badge-row");
      badges.appendChild(window.TSU.ui.badge(user.sectionCode || "Unassigned", "section-badge"));
      if (user.isAdmin) badges.appendChild(window.TSU.ui.badge("Admin", "warn-badge"));
      row.appendChild(badges);
      row.addEventListener("click", () => selectUser(user));
      list.appendChild(row);
    });
  }

  function matchesFilter(user) {
    const text = `${user.displayName || ""} ${user.windowsUserName || ""} ${user.sectionCode || ""}`.toLowerCase();
    if (state.search && !text.includes(state.search)) return false;
    if (state.filter === "active") return user.isActive;
    if (state.filter === "inactive") return !user.isActive;
    if (["TSU", "TSUI", "TSUL", "TSUS"].includes(state.filter)) return user.sectionCode === state.filter;
    return true;
  }

  function selectUser(user) {
    state.selectedUserId = user.userId;
    q("[data-detail-name]").textContent = user.displayName || user.windowsUserName;
    q("[data-detail-identity]").textContent = user.windowsUserName;
    q("[data-detail-section]").textContent = user.sectionCode || "Not assigned";
    q("[data-detail-status]").textContent = user.isActive ? "Active" : "Inactive";
    q("[data-section-select]").value = user.sectionCode || "";
    q("[data-status-select]").value = String(user.isActive);
    q("[data-admin-select]").value = String(user.isAdmin);
    q("[data-route-preview]").textContent = user.sectionCode
      ? `This user routes to the ${user.sectionCode} dashboard when active.`
      : "This user cannot route to a dashboard until a section is assigned.";
    renderUsers();
  }

  function clearSelection() {
    state.selectedUserId = null;
    q("[data-detail-name]").textContent = "No user selected";
    q("[data-detail-identity]").textContent = "No user selected";
    q("[data-detail-section]").textContent = "Not assigned";
    q("[data-detail-status]").textContent = "Not selected";
    q("[data-section-select]").value = "";
    q("[data-status-select]").value = "false";
    q("[data-admin-select]").value = "false";
    q("[data-route-preview]").textContent = "Select a user to preview routing.";
  }

  function selectedPayload() {
    if (!state.selectedUserId) {
      throw new Error("Select a user first.");
    }
    return {
      userId: state.selectedUserId,
      sectionCode: q("[data-section-select]").value,
      isActive: q("[data-status-select]").value === "true",
      isAdmin: q("[data-admin-select]").value === "true"
    };
  }

  async function saveUser() {
    try {
      await window.TSU.api.post("api/users/update.ashx", selectedPayload());
      window.TSU.ui.setMessage("User assignment saved.", "success");
      await loadUsers();
    } catch (error) {
      window.TSU.ui.setMessage(error.message, "error");
    }
  }

  async function setStatus(isActive) {
    if (!state.selectedUserId) {
      window.TSU.ui.setMessage("Select a user first.", "error");
      return;
    }
    try {
      await window.TSU.api.post("api/users/set-status.ashx", { userId: state.selectedUserId, isActive });
      window.TSU.ui.setMessage(isActive ? "User activated." : "User deactivated.", "success");
      await loadUsers();
    } catch (error) {
      window.TSU.ui.setMessage(error.message, "error");
    }
  }

  async function deleteUser() {
    if (!state.selectedUserId) {
      window.TSU.ui.setMessage("Select a user first.", "error");
      return;
    }

    if (!window.confirm("Delete this user record? Users with post history cannot be deleted.")) return;

    try {
      await window.TSU.api.post("api/users/delete.ashx", { userId: state.selectedUserId });
      window.TSU.ui.setMessage("User deleted.", "success");
      clearSelection();
      await loadUsers();
    } catch (error) {
      window.TSU.ui.setMessage(error.message, "error");
    }
  }

  await init();
}());
