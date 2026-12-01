mergeInto(LibraryManager.library, {
  ProjectLSD_IsFullscreen: function () {
    return window.projectLsdFullscreen && window.projectLsdFullscreen.isActive() ? 1 : 0;
  },
  ProjectLSD_ToggleFullscreen: function () {
    if (window.projectLsdFullscreen) window.projectLsdFullscreen.toggle();
  }
});
