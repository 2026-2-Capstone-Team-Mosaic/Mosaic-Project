mergeInto(LibraryManager.library, {
  MosaicSlideMode: function () { return window.MosaicSlides ? 1 : 0; },
  MosaicTourValue: function (field) {
    var pose = window.MosaicSlides.pose;
    return pose ? pose[field] : 0;
  },
  MosaicSlideCommand: function () {
    var bridge = window.MosaicSlides;
    var next = bridge.command;
    if (!next) return 0;
    bridge.command = '';
    var length = lengthBytesUTF8(next) + 1;
    var ptr = _malloc(length);
    stringToUTF8(next, ptr, length);
    return ptr;
  },
  MosaicSlideState: function (ptr) {
    window.MosaicSlides.receive(JSON.parse(UTF8ToString(ptr)));
  }
});
