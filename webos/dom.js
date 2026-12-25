// Element.closest jest dopiero od Chrome 41.
if (!Element.prototype.closest) {
  Element.prototype.closest = function (selector) {
    var matches = Element.prototype.matches || Element.prototype.webkitMatchesSelector;
    for (var el = this; el && el.nodeType === 1; el = el.parentNode) if (matches.call(el, selector)) return el;
    return null;
  };
}
