mergeInto(LibraryManager.library, {
  DrillIsMobilePhone: function () {
    var agent = (typeof navigator !== 'undefined' && navigator.userAgent) || '';
    return /iPhone|iPod|Android.*Mobile|Mobile.*Android/i.test(agent) ? 1 : 0;
  }
});
