mergeInto(LibraryManager.library, {
  DrillInstallPortraitFrame: function () {
    if (window.__drillPortraitFrameInstalled) return;
    var canvas = Module['canvas'];
    if (!canvas) return;
    window.__drillPortraitFrameInstalled = true;
    canvas.classList.add('drill-portrait-canvas');

    // The Unity index.html is replaced on CrazyGames, so the frame lives in the
    // compiled plugin. Unity still owns the canvas and its actual pixel size.
    var style = document.createElement('style');
    style.id = 'drill-portrait-frame';
    style.textContent = '\n' +
      'html,body{margin:0!important;width:100%!important;height:100%!important;overflow:hidden!important}' +
      'body{background-color:#07172c!important;background-image:' +
      'repeating-linear-gradient(90deg,transparent 0,transparent 74px,rgba(0,7,19,.48) 75px,rgba(0,7,19,.48) 80px),' +
      'repeating-linear-gradient(0deg,transparent 0,transparent 96px,rgba(0,5,16,.55) 97px,rgba(0,5,16,.55) 102px),' +
      'linear-gradient(90deg,#071729,#123b60 17%,#0b2946 34%,#071729 50%,#0b2946 66%,#123b60 83%,#071729)!important}' +
      '@media (orientation:landscape){body::before,body::after{content:"";position:fixed;top:0;bottom:0;width:12px;pointer-events:none;' +
      'background:linear-gradient(90deg,#2b160c 0 2px,#9c3c0b 2px 4px,#ec7c17 4px 8px,#72300e 8px 10px,#130c0a 10px);' +
      'box-shadow:0 0 0 2px #061426,4px 0 0 #1c4962}body::before{left:18%}body::after{right:18%}}' +
      '@media (orientation:landscape){canvas.drill-portrait-canvas' +
      '{position:fixed!important;left:50%!important;top:0!important;transform:translateX(-50%)!important;' +
      'width:min(100vw,56.25vh)!important;height:100vh!important;box-shadow:0 0 0 4px #061426,0 0 0 7px #1577a3!important}}';
    document.head.appendChild(style);
    window.dispatchEvent(new Event('resize'));
  }
});
