(async function () {
  "use strict";

  const sections = ["TSUI", "TSUL", "TSUS"];
  const state = { posts: [], filters: { TSUI: "all", TSUL: "all", TSUS: "all" } };
  const grid = document.querySelector("[data-command-grid]");

  async function init() {
    const user = await window.TSU.auth.requireAdmin();
    if (!user) return;
    window.TSU.ui.renderUserMeta(user, "All Section Posts");
    await loadPosts();
  }

  async function loadPosts() {
    try {
      const data = await window.TSU.api.get("api/posts/list.ashx");
      state.posts = (data.posts || []).filter((post) => sections.includes(post.sectionCode));
      render();
    } catch (error) {
      grid.innerHTML = "";
      grid.appendChild(window.TSU.ui.el("div", "empty-state", error.message));
    }
  }

  function render() {
    grid.innerHTML = "";
    sections.forEach((sectionCode) => grid.appendChild(renderColumn(sectionCode)));
  }

  function renderColumn(sectionCode) {
    const posts = state.posts.filter((post) => post.sectionCode === sectionCode);
    const visible = posts.filter((post) => {
      const filter = state.filters[sectionCode];
      if (filter === "active") return post.isActive;
      if (filter === "inactive") return !post.isActive;
      return true;
    });

    const column = window.TSU.ui.el("section", "section-command-column");
    const header = window.TSU.ui.el("div", "section-header");
    header.appendChild(window.TSU.ui.el("h2", "section-title", sectionCode));
    header.appendChild(window.TSU.ui.el("span", "section-count", `${posts.length} posts`));
    column.appendChild(header);
    column.appendChild(window.TSU.ui.el("p", "column-note", "Deactivate active posts or reactivate inactive posts when completion dates are valid."));

    const filters = window.TSU.ui.el("div", "filters");
    ["all", "active", "inactive"].forEach((filter) => {
      const button = window.TSU.ui.el("button", "filter", label(filter));
      button.type = "button";
      button.classList.toggle("active", state.filters[sectionCode] === filter);
      button.addEventListener("click", () => {
        state.filters[sectionCode] = filter;
        render();
      });
      filters.appendChild(button);
    });
    column.appendChild(filters);

    const list = window.TSU.ui.el("div", "list");
    if (!visible.length) {
      list.appendChild(window.TSU.ui.el("div", "empty-state", "No posts"));
    } else {
      visible.forEach((post) => list.appendChild(renderPost(post)));
    }
    column.appendChild(list);
    return column;
  }

  function renderPost(post) {
    const completion = window.TSU.dates.completionStatus(post.estimatedCompletionDate);
    const refresh = window.TSU.dates.refreshStatus(post.updatedUtc);
    const card = window.TSU.ui.el("article", "post-card");
    card.classList.toggle("inactive", !post.isActive);
    card.classList.toggle("due-soon", completion.key === "due-soon");

    const top = window.TSU.ui.el("div", "row-top");
    top.appendChild(window.TSU.ui.el("h3", "post-title", post.title));
    top.appendChild(window.TSU.ui.badge(post.isActive ? "Active" : "Inactive", post.isActive ? "active-badge" : "inactive-badge"));
    card.appendChild(top);

    const dates = window.TSU.ui.el("div", "date-grid");
    dates.appendChild(dateBox("Updated", window.TSU.dates.formatDate(post.updatedUtc)));
    dates.appendChild(dateBox("Complete", window.TSU.dates.formatDate(post.estimatedCompletionDate)));
    card.appendChild(dates);

    const warnings = window.TSU.ui.el("div", "warning-row");
    if (post.isActive && refresh.key === "needs-refresh") warnings.appendChild(window.TSU.ui.badge(refresh.label, "danger-badge"));
    if (completion.key === "due-soon" || completion.key === "expired") warnings.appendChild(window.TSU.ui.badge(completion.label, completion.className));
    card.appendChild(warnings);

    const button = window.TSU.ui.el("button", post.isActive ? "danger" : "primary", post.isActive ? "Deactivate Post" : "Reactivate Post");
    button.type = "button";
    if (!post.isActive && completion.key === "expired") {
      button.textContent = "Update Completion Date Required";
      button.className = "secondary";
      button.disabled = true;
    } else {
      button.addEventListener("click", () => setStatus(post, !post.isActive));
    }
    card.appendChild(button);
    return card;
  }

  function dateBox(labelText, value) {
    const box = window.TSU.ui.el("div", "date-box");
    box.appendChild(window.TSU.ui.el("span", "date-label", labelText));
    box.appendChild(document.createTextNode(value));
    return box;
  }

  async function setStatus(post, isActive) {
    try {
      await window.TSU.api.post("api/posts/set-status.ashx", { postId: post.postId, isActive });
      await loadPosts();
    } catch (error) {
      window.alert(error.message);
    }
  }

  function label(filter) {
    if (filter === "all") return "All";
    if (filter === "active") return "Active";
    return "Inactive";
  }

  await init();
}());
