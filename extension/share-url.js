(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.DHShare = factory();
  }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var ID_PATTERN = /^[A-Za-z0-9_-]+$/;

  function isDomain(host, domain) {
    return host === domain || host.slice(-domain.length - 1) === '.' + domain;
  }

  function supportedHost(host) {
    var value = String(host || '').toLowerCase().replace(/\.$/, '');
    if (!value) return null;
    if (isDomain(value, 'youtube.com') || isDomain(value, 'youtube-nocookie.com') || value === 'youtu.be') return 'youtube';
    if (isDomain(value, 'instagram.com')) return 'instagram';
    if (isDomain(value, 'tiktok.com')) return 'tiktok';
    if (isDomain(value, 'vk.com') || isDomain(value, 'vk.ru') || isDomain(value, 'vkvideo.ru')) return 'vk';
    if (isDomain(value, 'rutube.ru')) return 'rutube';
    return null;
  }

  function canonicalYouTube(host, path, params) {
    var id = null;
    if (host === 'youtu.be') {
      id = path.split('/').filter(Boolean)[0] || null;
    } else {
      var trimmed = path.replace(/\/+$/, '');
      if (trimmed.toLowerCase() === '/watch') {
        id = params.get('v');
      } else {
        var match = /^\/(shorts|live|embed|v)\/([^/]+)/i.exec(path);
        if (match) id = match[2];
      }
    }
    if (!id || id.length !== 11 || !ID_PATTERN.test(id)) return null;
    return 'https://www.youtube.com/watch?v=' + id;
  }

  function canonicalUrl(input) {
    var parsed;
    try {
      parsed = new URL(String(input || ''));
    } catch (e) {
      return null;
    }
    if (parsed.protocol !== 'https:' && parsed.protocol !== 'http:') return null;
    if (parsed.username || parsed.password) return null;
    if (parsed.port && parsed.port !== '80' && parsed.port !== '443') return null;
    var host = parsed.hostname.toLowerCase().replace(/\.$/, '');
    var site = supportedHost(host);
    if (!site) return null;
    var path = parsed.pathname || '/';
    var params = parsed.searchParams;

    if (site === 'youtube') {
      return canonicalYouTube(host, path, params);
    }
    if (site === 'instagram') {
      var instagram = /^\/(p|reel|reels|tv)\/([A-Za-z0-9_-]{5,64})(?:\/|$)/i.exec(path);
      if (!instagram) return null;
      var kind = instagram[1].toLowerCase();
      if (kind === 'reels') kind = 'reel';
      return 'https://www.instagram.com/' + kind + '/' + instagram[2] + '/';
    }
    if (site === 'tiktok') {
      var video = /^\/@([A-Za-z0-9_.-]{2,40})\/video\/([0-9]{8,30})(?:\/|$)/i.exec(path);
      if (video) return 'https://www.tiktok.com/@' + video[1] + '/video/' + video[2];
      var shortVideo = /^\/t\/([A-Za-z0-9_-]{5,40})(?:\/|$)/i.exec(path);
      if (shortVideo) return 'https://www.tiktok.com/t/' + shortVideo[1] + '/';
      return null;
    }
    if (site === 'vk') {
      var vkPath = /^\/(video|clip)(-?\d+_\d+)(?:\/|$)/i.exec(path);
      if (vkPath) return 'https://vk.com/' + vkPath[1].toLowerCase() + vkPath[2];
      var z = params.get('z');
      var zMatch = z ? /^video(-?\d+_\d+)$/i.exec(z) : null;
      if (zMatch) return 'https://vk.com/video' + zMatch[1];
      return null;
    }
    if (site === 'rutube') {
      var rutube = /^\/(video|shorts)\/([A-Za-z0-9_-]{8,64})(?:\/|$)/i.exec(path);
      if (!rutube) return null;
      return 'https://rutube.ru/' + rutube[1].toLowerCase() + '/' + rutube[2] + '/';
    }
    return null;
  }

  return {
    canonicalUrl: canonicalUrl,
    supportedHost: supportedHost
  };
});
