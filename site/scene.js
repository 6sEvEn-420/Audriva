// Audriva 3D stage.
// - WebGL2 renderer via self-hosted Three.js (loaded after first paint).
// - Fullscreen ray-traced space backdrop: analytic ray-sphere + ray-plane
//   intersections for the ringed planet, shadow rays for ring/planet shadows,
//   procedural starfield with parallax, dithering.
// - Real-time relay rig: phone, translucent Audriva window, speaker, energy
//   ribbons, flowing particles, PBR materials + PMREM environment lighting.
// - Scroll-scrubbed chapter choreography, damped pointer parallax, adaptive DPR,
//   visibility/offscreen pausing, reduced-motion still mode, poster fallback.

const TAU = Math.PI * 2;
const DEG = Math.PI / 180;

const SPACE_VERT = /* glsl */ `
  varying vec2 vUv;
  void main() {
    vUv = uv;
    gl_Position = vec4(position.xy, 0.0, 1.0);
  }
`;

const SPACE_FRAG = /* glsl */ `
  precision highp float;
  varying vec2 vUv;
  uniform vec2 uRes;
  uniform float uTime;
  uniform vec2 uPointer;
  uniform vec3 uPlanet;
  uniform float uPlanetBright;

  float hash21(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
  }
  float noise2(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
               mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
  }
  float fbm(vec2 p) {
    float v = 0.0;
    float a = 0.5;
    mat2 r = mat2(0.8, -0.6, 0.6, 0.8);
    for (int i = 0; i < 4; i++) {
      v += a * noise2(p);
      p = r * p * 2.03 + vec2(11.3, 7.1);
      a *= 0.5;
    }
    return v;
  }

  vec3 starLayer(vec2 p, float t, float scale, float density, float seed) {
    vec3 col = vec3(0.0);
    vec2 g = p * scale;
    vec2 id = floor(g);
    vec2 f = fract(g);
    for (int y = -1; y <= 1; y++) {
      for (int x = -1; x <= 1; x++) {
        vec2 o = vec2(float(x), float(y));
        vec2 cid = id + o;
        float h = hash21(cid + seed);
        if (h < density) {
          vec2 pos = vec2(hash21(cid + seed + 3.7), hash21(cid + seed + 9.2));
          float rad = mix(0.03, 0.09, hash21(cid + seed + 5.1));
          float d = length(f - o - pos);
          float core = smoothstep(rad, 0.0, d);
          float halo = smoothstep(rad * 3.0, 0.0, d) * 0.14;
          float tw = 0.74 + 0.26 * sin(t * (0.7 + h * 14.0) + h * 58.0);
          vec3 tint = mix(vec3(0.66, 0.82, 1.0), vec3(1.0, 0.86, 0.68), hash21(cid + seed + 13.7));
          if (hash21(cid + seed + 7.3) > 0.88) tint = vec3(0.62, 0.93, 1.0);
          col += tint * (core + halo) * tw * (0.4 + 0.6 * hash21(cid + seed + 21.0));
        }
      }
    }
    return col;
  }

  float ringDensity(float x) {
    float inner = smoothstep(1.38, 1.47, x);
    float outer = 1.0 - smoothstep(2.22, 2.35, x);
    float band = 0.52 + 0.26 * sin(x * 46.0) + 0.14 * sin(x * 97.0 + 1.7) + 0.08 * sin(x * 19.0 + 0.5);
    float gapA = smoothstep(0.018, 0.06, abs(x - 1.96));
    float gapB = smoothstep(0.012, 0.045, abs(x - 1.62));
    float gapC = smoothstep(0.008, 0.03, abs(x - 2.15));
    return clamp(inner * outer * band * gapA * gapB * gapC, 0.0, 1.0) * 0.82;
  }

  vec3 ringColor(float x) {
    vec3 c1 = vec3(0.94, 0.80, 0.58);
    vec3 c2 = vec3(0.80, 0.59, 0.36);
    vec3 c3 = vec3(0.60, 0.72, 0.84);
    float m = 0.5 + 0.5 * sin(x * 31.0 + 0.4);
    vec3 c = mix(c1, c2, m);
    float icy = smoothstep(1.48, 1.58, x) * (1.0 - smoothstep(1.72, 1.86, x));
    return mix(c, c3, icy * 0.42);
  }

  float ringShadowOnPlanet(vec3 pos, vec3 L, vec3 C, vec3 nRing, float R) {
    float d = dot(L, nRing);
    if (abs(d) < 1e-4) return 1.0;
    float t = dot(C - pos, nRing) / d;
    if (t <= 0.0) return 1.0;
    vec3 hp = pos + L * t - C;
    float x = length(hp) / R;
    return 1.0 - ringDensity(x) * 0.72;
  }

  float ringShadowFromPlanet(vec3 pos, vec3 L, vec3 C, float R) {
    vec3 oc = pos - C;
    float b = dot(oc, L);
    float c = dot(oc, oc) - R * R;
    float h = b * b - c;
    if (h > 0.0 && (-b - sqrt(h)) > 0.0) return 0.0;
    return 1.0;
  }

  void main() {
    float aspect = uRes.x / uRes.y;
    vec2 q = (vUv * 2.0 - 1.0) * vec2(aspect, 1.0);
    q -= uPointer * vec2(0.045, -0.035);

    vec3 ro = vec3(0.0);
    vec3 rd = normalize(vec3(q, 1.65));

    // Deep-space base + nebula clouds
    vec3 col = vec3(0.010, 0.019, 0.040);
    float nebA = fbm(q * 2.05 + vec2(3.1, 1.7) + uPointer * 0.08);
    float nebB = fbm(q * 4.1 + vec2(-1.2, 4.8));
    col += vec3(0.018, 0.055, 0.115) * smoothstep(0.34, 0.92, nebA) * 0.95;
    col += vec3(0.070, 0.040, 0.018) * smoothstep(0.55, 1.0, nebB) * 0.45;
    col += vec3(0.020, 0.045, 0.075) * smoothstep(0.62, 1.0, fbm(q * 1.3 + 7.0)) * 0.7;

    // Starfield (two layers, cell-wrapped so stars are never clipped)
    col += starLayer(q, uTime, 21.0, 0.11, 1.3) * 0.9;
    col += starLayer(q + 3.7, uTime, 43.0, 0.14, 17.4) * 0.55;

    // Ray-traced Saturn
    vec2 pc = vec2(uPlanet.x * aspect, uPlanet.y);
    vec3 C = normalize(vec3(pc, 1.65)) * 5.2;
    float R = 0.245 * uPlanet.z;
    vec3 L = normalize(vec3(0.60, 0.43, -0.67));
    vec3 nRing = normalize(vec3(-0.22, 0.86, 0.44));

    // Ray-sphere: planet
    vec3 oc = ro - C;
    float bS = dot(oc, rd);
    float cS = dot(oc, oc) - R * R;
    float hS = bS * bS - cS;
    float tPlanet = -1.0;
    if (hS > 0.0) {
      float t = -bS - sqrt(hS);
      if (t > 0.0) tPlanet = t;
    }

    // Ray-plane: rings
    float tRing = -1.0;
    float ringX = 0.0;
    float denom = dot(rd, nRing);
    if (abs(denom) > 1e-4) {
      float t = dot(C - ro, nRing) / denom;
      if (t > 0.0) {
        vec3 hp = ro + rd * t - C;
        float rr = length(hp) / R;
        if (rr > 1.36 && rr < 2.36) {
          tRing = t;
          ringX = rr;
        }
      }
    }

    bool planetHit = tPlanet > 0.0;

    if (planetHit) {
      vec3 P = ro + rd * tPlanet;
      vec3 N = normalize(P - C);
      float ang = uTime * 0.028;
      mat2 rot = mat2(cos(ang), -sin(ang), sin(ang), cos(ang));
      vec3 Nl = N;
      Nl.xz = rot * Nl.xz;
      float lat = clamp(Nl.y, -1.0, 1.0);
      float lon = atan(Nl.z, Nl.x);
      float warp = fbm(vec2(lon * 1.55 + 2.0, lat * 3.1 + uTime * 0.008));
      float bands = sin(lat * 11.0 + warp * 2.6 + sin(lon * 2.0) * 0.8);
      float bands2 = sin(lat * 23.0 + warp * 4.0 + 1.7);
      float v = 0.5 + 0.28 * bands + 0.14 * bands2;
      vec3 c1 = vec3(0.95, 0.80, 0.55);
      vec3 c2 = vec3(0.72, 0.50, 0.29);
      vec3 c3 = vec3(0.99, 0.93, 0.82);
      vec3 albedo = mix(c2, c1, smoothstep(0.2, 0.75, v));
      albedo = mix(albedo, c3, smoothstep(0.62, 0.9, v) * 0.55);
      albedo = mix(albedo, vec3(0.55, 0.67, 0.82), smoothstep(0.55, 0.95, abs(lat)) * 0.32);

      float ndl = max(dot(N, L), 0.0);
      float rsh = ringShadowOnPlanet(P, L, C, nRing, R);
      vec3 pcol = albedo * (ndl * rsh * 1.3 + 0.045);
      float fres = pow(1.0 - max(dot(N, -rd), 0.0), 3.0);
      pcol += vec3(0.32, 0.62, 0.92) * fres * (0.35 + 0.65 * ndl) * 0.85;
      // subtle warm bounce on the lit side
      pcol += vec3(0.9, 0.62, 0.32) * pow(max(dot(N, normalize(L + vec3(0.0, 0.0, -0.6))), 0.0), 6.0) * 0.12;
      col = pcol;
    }

    if (tRing > 0.0 && (!planetHit || tRing < tPlanet)) {
      float dens = ringDensity(ringX);
      if (dens > 0.004) {
        vec3 P = ro + rd * tRing;
        float psh = ringShadowFromPlanet(P, L, C, R);
        vec3 rcol = ringColor(ringX) * (0.42 + 0.78 * psh);
        vec3 hp = normalize(P - C);
        float spec = pow(max(dot(hp, normalize(L - rd)), 0.0), 28.0) * psh;
        rcol += vec3(0.95, 0.82, 0.58) * spec * 0.35;
        float a = dens * (0.96 * psh + 0.42 * (1.0 - psh));
        col = mix(col, rcol, clamp(a, 0.0, 1.0));
      }
    }

    // Atmospheric halo around the limb (missed rays only)
    if (!planetHit) {
      float bH = dot(C - ro, rd);
      vec3 closest = ro + rd * max(bH, 0.0);
      float dist = max(length(closest - C) - R, 0.0);
      float halo = exp(-dist * 22.0);
      halo += exp(-dist * 6.5) * 0.22;
      col += vec3(0.24, 0.54, 0.95) * halo * 0.42;
    }

    col *= uPlanetBright;

    // Film grain + dither to stop gradient banding
    float grain = (hash21(vUv * uRes + fract(uTime) * 73.0) - 0.5) / 255.0;
    col += grain;
    col = max(col, vec3(0.0));

    gl_FragColor = vec4(col, 1.0);
  }
`;

const BASIC_VERT = /* glsl */ `
  varying vec2 vUv;
  void main() {
    vUv = uv;
    gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
  }
`;

const PHONE_FRAG = /* glsl */ `
  precision highp float;
  varying vec2 vUv;
  uniform float uTime;
  uniform float uLevel;
  uniform float uMute;
  uniform float uHighlight;

  float sdRoundBox(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + r;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
  }

  void main() {
    vec2 uv = vUv;
    vec2 c = uv - 0.5;
    float d = sdRoundBox(c, vec2(0.5), 0.115);
    if (d > 0.0) discard;

    float lvl = max(uLevel, 0.0) * (1.0 - smoothstep(0.2, 0.8, uMute));

    vec3 col = mix(vec3(0.022, 0.045, 0.085), vec3(0.045, 0.105, 0.195), smoothstep(0.0, 1.0, uv.y));

    vec2 q = uv - vec2(0.5, 0.50);
    q.x *= 1.02;
    float r = length(q);

    // Pulse rings expanding from the centre
    float rings = 0.0;
    for (int i = 0; i < 3; i++) {
      float rr = 0.09 + fract(uTime * 0.16 + float(i) / 3.0) * 0.33;
      float fade = 1.0 - smoothstep(0.0, 0.42, rr - 0.09);
      rings += smoothstep(0.011, 0.0, abs(r - rr)) * fade;
    }
    rings *= (0.18 + 0.82 * lvl);
    col += vec3(0.30, 0.70, 0.95) * rings * 0.8;

    // Central orb
    float orb = smoothstep(0.132, 0.112, r);
    vec3 orbCol = mix(vec3(0.045, 0.12, 0.21), vec3(0.13, 0.36, 0.56), lvl);
    col = mix(col, orbCol, orb * 0.94);
    float ang = atan(q.y, q.x);
    float arc = smoothstep(0.013, 0.0, abs(r - 0.137)) * smoothstep(0.15, 0.75, sin(ang * 3.0 + uTime * 0.85) * 0.5 + 0.5);
    col += vec3(0.96, 0.79, 0.46) * arc * (0.3 + 0.7 * lvl);
    float arc2 = smoothstep(0.011, 0.0, abs(r - 0.152)) * smoothstep(0.2, 0.8, sin(ang * 2.0 - uTime * 0.55 + 1.2) * 0.5 + 0.5);
    col += vec3(0.55, 0.85, 1.0) * arc2 * (0.2 + 0.6 * lvl);
    col += vec3(0.80, 0.94, 1.0) * smoothstep(0.022, 0.0, r) * (0.35 + 0.65 * lvl);

    // Waveform near the bottom
    float wy = 0.79;
    float wave = 0.0;
    float env = sin(clamp((uv.x - 0.13) / 0.74, 0.0, 1.0) * 3.14159265);
    float amp = (0.009 + 0.095 * lvl) * env;
    float y = wy
      + sin((uv.x - 0.13) * 46.0 + uTime * 4.4) * amp
      + sin((uv.x - 0.13) * 21.0 - uTime * 2.7) * amp * 0.45;
    wave = smoothstep(0.0085, 0.0, abs(uv.y - y)) * smoothstep(0.13, 0.17, uv.x) * (1.0 - smoothstep(0.83, 0.87, uv.x));
    vec3 waveCol = mix(vec3(0.36, 0.80, 0.99), vec3(0.99, 0.81, 0.48), smoothstep(0.15, 0.85, uv.x));
    col += waveCol * wave * (0.22 + 0.78 * lvl);

    // Three small playback dots
    for (int i = 0; i < 3; i++) {
      vec2 dp = uv - vec2(0.43 + float(i) * 0.07, 0.915);
      col += vec3(0.78, 0.90, 1.0) * smoothstep(0.011, 0.0, length(dp)) * (i == 0 ? 0.7 : 0.32);
    }

    // Subtle glass scanline + vignette + rim
    col *= 0.93 + 0.07 * sin(uv.y * 300.0);
    col *= 1.0 - 0.28 * smoothstep(0.36, 0.74, length(c));
    float edge = smoothstep(-0.022, 0.0, d);
    col += vec3(0.42, 0.82, 1.0) * edge * (0.18 + 0.75 * uHighlight);

    float alpha = smoothstep(0.0, -0.006, d);
    gl_FragColor = vec4(col, alpha);
  }
`;

const APP_FRAG = /* glsl */ `
  precision highp float;
  varying vec2 vUv;
  uniform sampler2D uMap;
  uniform float uTime;
  uniform float uLevel;
  uniform float uMute;
  uniform float uHighlight;

  float sdRoundBox(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + r;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
  }

  void main() {
    vec2 c = vUv - 0.5;
    float d = sdRoundBox(c, vec2(0.5), 0.052);
    if (d > 0.0) discard;

    vec3 col = texture2D(uMap, vUv).rgb;
    // Vignette
    col *= 1.0 - 0.16 * smoothstep(0.42, 0.74, length(c));
    // Soft glass sheen drift
    float sheen = smoothstep(0.2, 0.0, abs((vUv.x + vUv.y * 0.5) - 0.38 - sin(uTime * 0.16) * 0.12));
    col += vec3(0.35, 0.62, 0.82) * sheen * 0.032;
    // Fine scanlines
    col *= 0.968 + 0.032 * sin(vUv.y * 430.0);
    // Signal energy + highlight (never darkens the real window UI, even when muted)
    float lvl = max(uLevel, 0.0) * (1.0 - smoothstep(0.2, 0.8, uMute));
    col *= 1.0 + 0.08 * lvl + 0.14 * uHighlight;
    // Edge rim light
    float edge = smoothstep(-0.05, 0.0, d);
    col = mix(col, vec3(0.56, 0.85, 0.96), edge * (0.28 + 0.62 * uHighlight + 0.2 * lvl));

    gl_FragColor = vec4(col, 1.0);
  }
`;

const RIBBON_FRAG = /* glsl */ `
  precision highp float;
  varying vec2 vUv;
  uniform float uFlowTime;
  uniform float uIntensity;
  uniform float uPhase;
  uniform float uAlphaScale;
  uniform vec3 uColorA;
  uniform vec3 uColorB;

  void main() {
    float x = vUv.x;
    float flow = fract(x * 1.7 - uFlowTime * 0.25 + uPhase);
    float comet = smoothstep(0.0, 0.2, flow) * (1.0 - smoothstep(0.2, 0.58, flow));
    float wave = 0.5 + 0.5 * sin((x * 24.0 - uFlowTime * 2.6 + uPhase * 6.0) * 6.28318);
    vec3 col = mix(uColorA, uColorB, smoothstep(0.05, 0.95, x));
    float alpha = (0.15 + 0.34 * wave + 0.66 * comet) * uIntensity * uAlphaScale;
    gl_FragColor = vec4(col * (0.72 + 1.15 * comet + 0.25 * wave), alpha);
  }
`;

const SPARK_VERT = /* glsl */ `
  attribute float aU;
  attribute float aSeed;
  uniform float uFlowTime;
  uniform float uPhase;
  uniform float uPointScale;
  varying float vPulse;
  varying float vU;
  varying float vSeed;

  void main() {
    vU = aU;
    vSeed = aSeed;
    vec4 mv = modelViewMatrix * vec4(position, 1.0);
    gl_Position = projectionMatrix * mv;
    float flow = fract(aU * 1.7 - uFlowTime * 0.25 + uPhase);
    float comet = smoothstep(0.0, 0.2, flow) * (1.0 - smoothstep(0.2, 0.55, flow));
    vPulse = comet;
    gl_PointSize = (1.6 + 6.5 * comet) * uPointScale;
  }
`;

const SPARK_FRAG = /* glsl */ `
  precision highp float;
  varying float vPulse;
  varying float vU;
  uniform vec3 uColorA;
  uniform vec3 uColorB;
  uniform float uIntensity;

  void main() {
    float d = length(gl_PointCoord - 0.5);
    float a = smoothstep(0.5, 0.0, d);
    if (a < 0.01) discard;
    vec3 col = mix(uColorA, uColorB, smoothstep(0.1, 0.9, vU));
    gl_FragColor = vec4(col * (0.82 + 1.5 * vPulse), a * (0.12 + 0.88 * vPulse) * uIntensity);
  }
`;

const DUST_VERT = /* glsl */ `
  attribute float aSeed;
  attribute float aSize;
  uniform float uTime;
  uniform float uPointScale;
  varying float vTw;
  varying float vSeed;

  void main() {
    vSeed = aSeed;
    vec3 p = position;
    p.x += sin(uTime * 0.16 + aSeed * 31.0) * 0.22;
    p.y += cos(uTime * 0.2 + aSeed * 47.0) * 0.18;
    p.z += sin(uTime * 0.11 + aSeed * 19.0) * 0.16;
    vec4 mv = modelViewMatrix * vec4(p, 1.0);
    gl_Position = projectionMatrix * mv;
    vTw = 0.55 + 0.45 * sin(uTime * (0.6 + aSeed * 1.4) + aSeed * 90.0);
    gl_PointSize = aSize * uPointScale * (0.7 + 0.5 * vTw);
  }
`;

const DUST_FRAG = /* glsl */ `
  precision highp float;
  varying float vTw;
  varying float vSeed;
  uniform float uOpacity;

  void main() {
    float d = length(gl_PointCoord - 0.5);
    float a = smoothstep(0.5, 0.0, d);
    if (a < 0.02) discard;
    vec3 col = mix(vec3(0.56, 0.84, 1.0), vec3(1.0, 0.82, 0.55), step(0.72, fract(vSeed * 7.13)));
    gl_FragColor = vec4(col, a * vTw * uOpacity);
  }
`;

function mulberry32(seed) {
  let a = seed >>> 0;
  return function rand() {
    a |= 0;
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function roundedRectShape(width, height, radius) {
  const x = -width / 2;
  const y = -height / 2;
  const s = new THREE.Shape();
  s.moveTo(x + radius, y);
  s.lineTo(x + width - radius, y);
  s.quadraticCurveTo(x + width, y, x + width, y + radius);
  s.lineTo(x + width, y + height - radius);
  s.quadraticCurveTo(x + width, y + height, x + width - radius, y + height);
  s.lineTo(x + radius, y + height);
  s.quadraticCurveTo(x, y + height, x, y + height - radius);
  s.lineTo(x, y + radius);
  s.quadraticCurveTo(x, y, x + radius, y);
  return s;
}

function roundedRectGeometry(width, height, radius, depth, bevel, curveSegments = 8) {
  const geo = new THREE.ExtrudeGeometry(roundedRectShape(width, height, radius), {
    depth,
    bevelEnabled: bevel > 0,
    bevelThickness: bevel,
    bevelSize: bevel,
    bevelSegments: 2,
    curveSegments,
    steps: 1
  });
  geo.center();
  return geo;
}

function makeGlowTexture() {
  const c = document.createElement("canvas");
  c.width = 128;
  c.height = 128;
  const g = c.getContext("2d");
  const grad = g.createRadialGradient(64, 64, 0, 64, 64, 64);
  grad.addColorStop(0, "rgba(255,255,255,1)");
  grad.addColorStop(0.32, "rgba(255,255,255,0.44)");
  grad.addColorStop(0.68, "rgba(255,255,255,0.1)");
  grad.addColorStop(1, "rgba(255,255,255,0)");
  g.fillStyle = grad;
  g.fillRect(0, 0, 128, 128);
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

function buildEnvironment(renderer) {
  const pmrem = new THREE.PMREMGenerator(renderer);
  const envScene = new THREE.Scene();
  envScene.background = new THREE.Color(0x03060b);
  const card = (hex, intensity, pos, size) => {
    const mat = new THREE.MeshBasicMaterial({ color: new THREE.Color(hex).multiplyScalar(intensity), side: THREE.DoubleSide });
    const mesh = new THREE.Mesh(new THREE.PlaneGeometry(size[0], size[1]), mat);
    mesh.position.set(pos[0], pos[1], pos[2]);
    mesh.lookAt(0, 0, 0);
    envScene.add(mesh);
  };
  card(0x8fd8f2, 2.6, [-6, 2.5, 4], [6, 7]);
  card(0xe2b15f, 3.4, [6, 1.5, 3], [4.5, 6]);
  card(0xffffff, 1.6, [0, 6, 2], [7, 3]);
  card(0x2a5c99, 1.2, [0, -1, -7], [12, 8]);
  card(0x8fd8f2, 1.1, [-4, -3, -2], [4, 4]);
  const rt = pmrem.fromScene(envScene, 0.04);
  pmrem.dispose();
  envScene.traverse((obj) => {
    if (obj.isMesh) {
      obj.geometry.dispose();
      obj.material.dispose();
    }
  });
  return rt.texture;
}

// Cheap wrapper so scene.js can still be parsed if THREE is not yet loaded at import time.
let THREE = null;

function whenIdle(callback) {
  if ("requestIdleCallback" in window) {
    window.requestIdleCallback(callback, { timeout: 1800 });
  } else {
    window.setTimeout(callback, 140);
  }
}

function start() {
  const root = document.documentElement;
  const ui = (window.AudrivaUI = window.AudrivaUI || { step: 0, gain: 1, muted: false, reducedMotion: false });
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
  const savData = navigator.connection && navigator.connection.saveData === true;
  const canvas = document.getElementById("gl");
  if (!canvas) return;
  if (savData) return;

  const attrs = {
    alpha: false,
    antialias: true,
    depth: true,
    stencil: false,
    powerPreference: "high-performance",
    preserveDrawingBuffer: false
  };
  let gl = null;
  try {
    gl = canvas.getContext("webgl2", attrs);
  } catch (err) {
    gl = null;
  }
  if (!gl) return;
  // Phones and narrow tablets get the fast poster + 2D scope instead of a WebGL context.
  if (window.innerWidth < 1024) return;

  let contextLost = false;
  let handleContextLost = null;
  const fail = () => {
    root.classList.remove("has-3d", "is-story-active");
    canvas.addEventListener("webglcontextlost", (event) => event.preventDefault(), false);
  };

  canvas.addEventListener(
    "webglcontextlost",
    (event) => {
      event.preventDefault();
      contextLost = true;
      if (handleContextLost) handleContextLost();
      root.classList.remove("has-3d", "is-story-active");
    },
    false
  );
  canvas.addEventListener(
    "webglcontextrestored",
    () => {
      // Rebuild the whole stage once; fall back to the poster if it happens twice.
      try {
        const key = "audriva-webgl-restored-at";
        const last = Number(window.sessionStorage.getItem(key) || 0);
        if (Date.now() - last > 60000) {
          window.sessionStorage.setItem(key, String(Date.now()));
          window.location.reload();
        }
      } catch (err) {
        /* sessionStorage can be blocked; poster remains */
      }
    },
    false
  );

  import("./vendor/three.min.js")
    .then((mod) => {
      THREE = mod;
      try {
        initStage();
      } catch (err) {
        if (window.console && console.warn) console.warn("Audriva 3D stage disabled:", err);
        fail();
      }
    })
    .catch((err) => {
      if (window.console && console.warn) console.warn("Audriva 3D stage unavailable:", err);
      fail();
    });

  function initStage() {
    const renderer = new THREE.WebGLRenderer({
      canvas,
      context: gl,
      antialias: true,
      alpha: false,
      powerPreference: "high-performance"
    });
    renderer.outputColorSpace = THREE.SRGBColorSpace;
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = 1.08;
    renderer.autoClear = false;
    renderer.info.autoReset = false;
    renderer.setClearColor(0x04070d, 1);

    /* ---------------- Renderer / camera / scene basics ---------------- */

    const camera = new THREE.PerspectiveCamera(32, 1, 0.1, 80);
    const scene = new THREE.Scene();
    scene.environment = buildEnvironment(renderer);

    scene.add(new THREE.HemisphereLight(0xbfe8ff, 0x0a0f1a, 0.65));
    const keyLight = new THREE.DirectionalLight(0xfff0d8, 2.4);
    keyLight.position.set(4.5, 5, 6);
    scene.add(keyLight);
    const rimLight = new THREE.DirectionalLight(0x7fd4ff, 2.6);
    rimLight.position.set(-5, 1.5, -3);
    scene.add(rimLight);
    const warmLight = new THREE.PointLight(0xffc26e, 26, 24, 2);
    warmLight.position.set(3.2, -1.2, 3.8);
    scene.add(warmLight);

    /* ---------------- Ray-traced space backdrop ---------------- */

    const bgScene = new THREE.Scene();
    const bgCamera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
    const bgUniforms = {
      uRes: { value: new THREE.Vector2(1, 1) },
      uTime: { value: 0 },
      uPointer: { value: new THREE.Vector2(0, 0) },
      uPlanet: { value: new THREE.Vector3(0.68, 0.54, 0.92) },
      uPlanetBright: { value: 1 }
    };
    const bgMaterial = new THREE.ShaderMaterial({
      uniforms: bgUniforms,
      vertexShader: SPACE_VERT,
      fragmentShader: SPACE_FRAG,
      depthTest: false,
      depthWrite: false
    });
    const bgMesh = new THREE.Mesh(new THREE.PlaneGeometry(2, 2), bgMaterial);
    bgMesh.frustumCulled = false;
    bgScene.add(bgMesh);

    /* ---------------- Relay rig ---------------- */

    const rigGroup = new THREE.Group();
    scene.add(rigGroup);

    const glowTexture = makeGlowTexture();
    const darkMetal = new THREE.MeshPhysicalMaterial({
      color: 0x111a25,
      metalness: 0.9,
      roughness: 0.3,
      clearcoat: 0.55,
      clearcoatRoughness: 0.28,
      envMapIntensity: 1.25
    });
    const darkMatte = new THREE.MeshStandardMaterial({
      color: 0x0a111a,
      metalness: 0.35,
      roughness: 0.62,
      envMapIntensity: 0.9
    });
    const chrome = new THREE.MeshPhysicalMaterial({
      color: 0xe3edf7,
      metalness: 1,
      roughness: 0.13,
      clearcoat: 1,
      clearcoatRoughness: 0.08,
      envMapIntensity: 1.5
    });

    const shared = {
      uTime: { value: 0 },
      uFlowTime: { value: 0 },
      uLevel: { value: 1 },
      uMute: { value: 0 },
      uHighlight: { value: 0 },
      uPhoneHighlight: { value: 0 },
      uAppHighlight: { value: 0 },
      uSpeakerHighlight: { value: 0 },
      uGain: { value: 1 },
      uPointScale: { value: 1 }
    };

    /* Phone */
    const phoneGroup = new THREE.Group();
    const PHONE_BASE = new THREE.Vector3(-2.38, -0.1, 0.36);
    phoneGroup.position.copy(PHONE_BASE);
    phoneGroup.rotation.set(-0.04, 0.33, -0.045);
    rigGroup.add(phoneGroup);

    const phoneBodyGeo = roundedRectGeometry(1.36, 2.76, 0.27, 0.15, 0.025, 10);
    const phoneBody = new THREE.Mesh(phoneBodyGeo, darkMetal);
    phoneGroup.add(phoneBody);

    const phoneEdgeGeo = new THREE.EdgesGeometry(phoneBodyGeo, 28);
    const phoneEdge = new THREE.LineSegments(
      phoneEdgeGeo,
      new THREE.LineBasicMaterial({ color: 0x8fd8f2, transparent: true, opacity: 0.2, depthWrite: false })
    );
    phoneEdge.scale.setScalar(1.006);
    phoneGroup.add(phoneEdge);

    const phoneScreenMat = new THREE.ShaderMaterial({
      uniforms: {
        uTime: shared.uTime,
        uLevel: shared.uLevel,
        uMute: shared.uMute,
        uHighlight: shared.uPhoneHighlight
      },
      vertexShader: BASIC_VERT,
      fragmentShader: PHONE_FRAG,
      transparent: true,
      depthWrite: true
    });
    const phoneScreen = new THREE.Mesh(new THREE.PlaneGeometry(1.19, 2.57), phoneScreenMat);
    phoneScreen.position.z = 0.112;
    phoneGroup.add(phoneScreen);

    const phoneHalo = new THREE.Sprite(
      new THREE.SpriteMaterial({
        map: glowTexture,
        color: 0x55c4f2,
        transparent: true,
        opacity: 0.3,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      })
    );
    phoneHalo.position.set(0, 0, -0.22);
    phoneHalo.scale.set(3.3, 4.6, 1);
    phoneGroup.add(phoneHalo);

    // Gold side button accent.
    const phoneButton = new THREE.Mesh(new THREE.BoxGeometry(0.045, 0.46, 0.08), new THREE.MeshBasicMaterial({ color: 0xe2b15f }));
    phoneButton.position.set(0.7, 0.55, 0.02);
    phoneGroup.add(phoneButton);

    /* Audriva window */
    const appGroup = new THREE.Group();
    const APP_BASE = new THREE.Vector3(0.96, 0.64, 0.08);
    appGroup.position.copy(APP_BASE);
    appGroup.rotation.set(0.03, -0.24, 0.0);
    rigGroup.add(appGroup);

    const appFrameGeo = roundedRectGeometry(3.2, 2.48, 0.17, 0.12, 0.022, 10);
    const appFrame = new THREE.Mesh(appFrameGeo, darkMetal);
    appGroup.add(appFrame);

    const appEdge = new THREE.LineSegments(
      new THREE.EdgesGeometry(appFrameGeo, 26),
      new THREE.LineBasicMaterial({ color: 0x8fd8f2, transparent: true, opacity: 0.3, depthWrite: false })
    );
    appEdge.scale.setScalar(1.004);
    appGroup.add(appEdge);

    const appTexture = new THREE.TextureLoader().load("assets/audriva-dark.png");
    appTexture.colorSpace = THREE.NoColorSpace;
    appTexture.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy());
    appTexture.generateMipmaps = true;
    appTexture.minFilter = THREE.LinearMipmapLinearFilter;
    appTexture.magFilter = THREE.LinearFilter;

    const appScreenMat = new THREE.ShaderMaterial({
      uniforms: {
        uMap: { value: appTexture },
        uTime: shared.uTime,
        uLevel: shared.uLevel,
        uMute: shared.uMute,
        uHighlight: shared.uAppHighlight
      },
      vertexShader: BASIC_VERT,
      fragmentShader: APP_FRAG,
      transparent: true,
      depthWrite: true
    });
    const appScreen = new THREE.Mesh(new THREE.PlaneGeometry(2.98, 2.27), appScreenMat);
    appScreen.position.z = 0.087;
    appGroup.add(appScreen);

    const appHalo = new THREE.Sprite(
      new THREE.SpriteMaterial({
        map: glowTexture,
        color: 0x4fbbe8,
        transparent: true,
        opacity: 0.18,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      })
    );
    appHalo.position.set(0, 0, -0.24);
    appHalo.scale.set(5.8, 4.7, 1);
    appGroup.add(appHalo);

    /* Speaker */
    const speakerGroup = new THREE.Group();
    const SPEAKER_BASE = new THREE.Vector3(2.98, -1.36, 0.56);
    speakerGroup.position.copy(SPEAKER_BASE);
    speakerGroup.rotation.set(0.08, -0.38, -0.04);
    rigGroup.add(speakerGroup);

    const speakerBody = new THREE.Mesh(new THREE.CylinderGeometry(0.5, 0.44, 0.2, 48, 1), darkMatte);
    speakerBody.rotation.x = Math.PI / 2;
    speakerGroup.add(speakerBody);

    const speakerRing = new THREE.Mesh(new THREE.TorusGeometry(0.46, 0.052, 16, 64), darkMetal);
    speakerRing.position.z = 0.09;
    speakerGroup.add(speakerRing);

    const speakerCone = new THREE.Mesh(
      new THREE.CylinderGeometry(0.38, 0.16, 0.1, 48, 1, true),
      new THREE.MeshPhysicalMaterial({
        color: 0x101a26,
        metalness: 0.85,
        roughness: 0.34,
        clearcoat: 0.4,
        envMapIntensity: 1.1,
        side: THREE.DoubleSide
      })
    );
    speakerCone.rotation.x = Math.PI / 2;
    speakerCone.position.z = 0.035;
    speakerGroup.add(speakerCone);

    const speakerCap = new THREE.Mesh(new THREE.SphereGeometry(0.15, 24, 16), chrome);
    speakerCap.scale.set(1, 1, 0.55);
    speakerCap.position.z = 0.1;
    speakerGroup.add(speakerCap);

    const speakerAccentMat = new THREE.MeshBasicMaterial({ color: 0x9be2fb, toneMapped: false });
    const speakerAccent = new THREE.Mesh(new THREE.TorusGeometry(0.305, 0.015, 8, 64), speakerAccentMat);
    speakerAccent.position.z = 0.116;
    speakerGroup.add(speakerAccent);

    const speakerHalo = new THREE.Sprite(
      new THREE.SpriteMaterial({
        map: glowTexture,
        color: 0x4fc2ee,
        transparent: true,
        opacity: 0.22,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      })
    );
    speakerHalo.position.set(0, 0, -0.12);
    speakerHalo.scale.set(2.6, 2.6, 1);
    speakerGroup.add(speakerHalo);

    const soundWaves = [];
    for (let i = 0; i < 3; i++) {
      const mat = new THREE.MeshBasicMaterial({
        color: i === 1 ? 0xe2b15f : 0x8fd8f2,
        transparent: true,
        opacity: 0,
        blending: THREE.AdditiveBlending,
        depthWrite: false,
        side: THREE.DoubleSide,
        toneMapped: false
      });
      const ring = new THREE.Mesh(new THREE.RingGeometry(0.48, 0.505, 64), mat);
      ring.position.z = 0.12;
      ring.userData.offset = i / 3;
      speakerGroup.add(ring);
      soundWaves.push(ring);
    }

    /* Energy ribbons */
    const ribbonCurves = [
      new THREE.CatmullRomCurve3(
        [
          new THREE.Vector3(-1.62, 0.32, 0.56),
          new THREE.Vector3(-1.43, 0.86, 0.74),
          new THREE.Vector3(-1.15, 1.03, 0.64),
          new THREE.Vector3(-0.99, 0.52, 0.52),
          new THREE.Vector3(-0.82, 0.12, 0.38),
          new THREE.Vector3(-0.69, 0.46, 0.26)
        ],
        false,
        "catmullrom",
        0.5
      ),
      new THREE.CatmullRomCurve3(
        [
          new THREE.Vector3(1.72, -0.42, 0.22),
          new THREE.Vector3(1.96, -1.02, 0.46),
          new THREE.Vector3(2.28, -0.98, 0.56),
          new THREE.Vector3(2.5, -0.82, 0.64),
          new THREE.Vector3(2.67, -1.1, 0.68)
        ],
        false,
        "catmullrom",
        0.5
      )
    ];

    const ribbonUniforms = [];
    const sparkUniforms = [];
    const ribbonMeshes = [];

    ribbonCurves.forEach((curve, index) => {
      const phase = index === 0 ? 0.0 : 0.37;
      const makeRibbonMat = (alphaScale) => {
        const uniforms = {
          uFlowTime: shared.uFlowTime,
          uIntensity: { value: 1 },
          uPhase: { value: phase },
          uAlphaScale: { value: alphaScale },
          uColorA: { value: new THREE.Color(0x86d8f7) },
          uColorB: { value: new THREE.Color(0xf0bd66) }
        };
        ribbonUniforms.push(uniforms);
        return new THREE.ShaderMaterial({
          uniforms,
          vertexShader: BASIC_VERT,
          fragmentShader: RIBBON_FRAG,
          transparent: true,
          blending: THREE.AdditiveBlending,
          depthWrite: false,
          side: THREE.FrontSide
        });
      };

      const outer = new THREE.Mesh(new THREE.TubeGeometry(curve, 96, 0.082, 6, false), makeRibbonMat(0.24));
      const core = new THREE.Mesh(new THREE.TubeGeometry(curve, 110, 0.028, 6, false), makeRibbonMat(1.0));
      outer.renderOrder = 4;
      core.renderOrder = 5;
      rigGroup.add(outer, core);
      ribbonMeshes.push(outer, core);

      // Flowing sparks along the curve.
      const count = 74;
      const positions = new Float32Array(count * 3);
      const us = new Float32Array(count);
      const seeds = new Float32Array(count);
      for (let i = 0; i < count; i++) {
        const t = (i + 0.5) / count;
        const p = curve.getPointAt(t);
        positions[i * 3] = p.x;
        positions[i * 3 + 1] = p.y;
        positions[i * 3 + 2] = p.z;
        us[i] = t;
        seeds[i] = (i * 0.6180339) % 1;
      }
      const sparkGeo = new THREE.BufferGeometry();
      sparkGeo.setAttribute("position", new THREE.BufferAttribute(positions, 3));
      sparkGeo.setAttribute("aU", new THREE.BufferAttribute(us, 1));
      sparkGeo.setAttribute("aSeed", new THREE.BufferAttribute(seeds, 1));
      const sparkMat = new THREE.ShaderMaterial({
        uniforms: {
          uFlowTime: shared.uFlowTime,
          uPhase: { value: phase },
          uPointScale: shared.uPointScale,
          uIntensity: { value: 1 },
          uColorA: { value: new THREE.Color(0x8bdcf8) },
          uColorB: { value: new THREE.Color(0xf4c672) }
        },
        vertexShader: SPARK_VERT,
        fragmentShader: SPARK_FRAG,
        transparent: true,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      });
      sparkUniforms.push(sparkMat.uniforms);
      const sparks = new THREE.Points(sparkGeo, sparkMat);
      sparks.renderOrder = 6;
      rigGroup.add(sparks);
    });

    /* Dust + orbit */
    const rand = mulberry32(4217);
    const dustCount = 90;
    const dustPos = new Float32Array(dustCount * 3);
    const dustSeed = new Float32Array(dustCount);
    const dustSize = new Float32Array(dustCount);
    for (let i = 0; i < dustCount; i++) {
      const angle = rand() * TAU;
      const radius = 1.6 + rand() * 3.4;
      dustPos[i * 3] = Math.cos(angle) * radius * 0.9;
      dustPos[i * 3 + 1] = (rand() - 0.5) * 4.6;
      dustPos[i * 3 + 2] = -1.2 + rand() * 3.2;
      dustSeed[i] = rand();
      dustSize[i] = 1.2 + rand() * 2.2;
    }
    const dustGeo = new THREE.BufferGeometry();
    dustGeo.setAttribute("position", new THREE.BufferAttribute(dustPos, 3));
    dustGeo.setAttribute("aSeed", new THREE.BufferAttribute(dustSeed, 1));
    dustGeo.setAttribute("aSize", new THREE.BufferAttribute(dustSize, 1));
    const dustMat = new THREE.ShaderMaterial({
      uniforms: {
        uTime: shared.uTime,
        uPointScale: shared.uPointScale,
        uOpacity: { value: 0.55 }
      },
      vertexShader: DUST_VERT,
      fragmentShader: DUST_FRAG,
      transparent: true,
      blending: THREE.AdditiveBlending,
      depthWrite: false
    });
    const dust = new THREE.Points(dustGeo, dustMat);
    dust.renderOrder = 3;
    rigGroup.add(dust);

    function makeOrbit(rx, ry, rotX, rotZ, opacity) {
      const pts = [];
      for (let i = 0; i < 180; i++) {
        const a = (i / 180) * TAU;
        const v = new THREE.Vector3(Math.cos(a) * rx, Math.sin(a) * ry, 0);
        v.applyAxisAngle(new THREE.Vector3(1, 0, 0), rotX);
        v.applyAxisAngle(new THREE.Vector3(0, 0, 1), rotZ);
        pts.push(v);
      }
      const geo = new THREE.BufferGeometry().setFromPoints(pts);
      const mat = new THREE.LineBasicMaterial({ color: 0x8fd8f2, transparent: true, opacity, depthWrite: false });
      const line = new THREE.LineLoop(geo, mat);
      return line;
    }

    const orbitA = makeOrbit(4.15, 2.15, 1.08, -0.3, 0.14);
    const orbitB = makeOrbit(3.4, 1.85, 1.2, 0.55, 0.08);
    orbitA.position.y = 0.08;
    orbitB.position.y = -0.12;
    rigGroup.add(orbitA, orbitB);

    const satellitePivot = new THREE.Group();
    satellitePivot.rotation.set(1.08, 0, -0.3);
    const satellite = new THREE.Mesh(
      new THREE.SphereGeometry(0.055, 16, 12),
      new THREE.MeshBasicMaterial({ color: 0xffd488, toneMapped: false })
    );
    satellite.position.set(4.15, 0, 0);
    satellitePivot.add(satellite);
    const satelliteGlow = new THREE.Sprite(
      new THREE.SpriteMaterial({
        map: glowTexture,
        color: 0xe2b15f,
        transparent: true,
        opacity: 0.7,
        blending: THREE.AdditiveBlending,
        depthWrite: false
      })
    );
    satelliteGlow.scale.set(0.7, 0.7, 1);
    satellite.add(satelliteGlow);
    satellitePivot.position.y = 0.08;
    rigGroup.add(satellitePivot);

    /* ---------------- Layout, chapters, state ---------------- */

    const RIG_W = 6.9;
    const RIG_H = 4.7;
    const FOV = camera.fov;
    const heroVisual = document.getElementById("hero-visual");
    const heroEl = document.getElementById("hero");
    const whyEl = document.getElementById("why");
    const howEl = document.getElementById("how-it-works");
    const labEl = document.getElementById("lab");
    const appEl = document.getElementById("app");
    const howGrid = document.querySelector(".how-grid");
    const labGrid = document.querySelector(".lab-grid");

    let vw = 1;
    let vh = 1;
    let aspect = 1;
    let mode = "full";
    let dpr = 1;
    let maxDpr = 2;
    let anchors = [0, 1, 2, 3];
    let chapterConfigs = [];
    let activeChapters = ["01 — Hero", "02 — The difference", "03 — Trace the signal", "04 — Signal lab"];

    const heroNames = ["01 — Hero", "02 — The difference", "03 — Trace the signal", "04 — Signal lab"];

    function cfg(placement, planet) {
      return {
        x: placement.x,
        y: placement.y,
        z: placement.z,
        scale: placement.scale,
        rotY: placement.rotY || 0,
        rotX: placement.rotX || 0,
        camZ: placement.camZ,
        planetX: planet.x,
        planetY: planet.y,
        planetScale: planet.scale,
        planetBright: planet.bright
      };
    }

    function placeAt(centerPx, centerPy, fitW, fitH, camZ) {
      const hh = Math.tan((FOV * DEG) / 2) * camZ;
      const hw = hh * aspect;
      const ndcX = (centerPx / vw) * 2 - 1;
      const ndcY = 1 - (centerPy / vh) * 2;
      const worldPerPx = (2 * hh) / vh;
      const sx = (fitW * worldPerPx) / RIG_W;
      const sy = (fitH * worldPerPx) / RIG_H;
      return {
        x: ndcX * hw,
        y: ndcY * hh,
        z: 0,
        scale: Math.max(0.16, Math.min(sx, sy, 1.0)),
        camZ
      };
    }

    function computeConfigs() {
      const scrollY = window.scrollY || 0;
      const docTop = (el) => el.getBoundingClientRect().top + scrollY;
      const docCenter = (el) => {
        const r = el.getBoundingClientRect();
        return docTop(el) + r.height / 2;
      };

      // Hero placement comes from the real DOM slot (the poster container).
      const hvRect = heroVisual.getBoundingClientRect();
      const hvLeft = hvRect.left;
      const hvTopDoc = hvRect.top + scrollY;
      const hvW = hvRect.width;
      const hvH = hvRect.height;

      const camHero = 9.2;
      const hhHero = Math.tan((FOV * DEG) / 2) * camHero;
      const hwHero = hhHero * aspect;

      // Hero: fit inside the poster slot.
      const heroPlace = placeAt(hvLeft + hvW / 2, hvTopDoc + hvH / 2, hvW * 0.97, hvH * 0.97, camHero);
      const heroCfg = cfg(heroPlace, { x: 0.68, y: 0.55, scale: 0.92, bright: 1.0 });
      heroCfg.rotY = -0.14;
      heroCfg.rotX = 0.02;

      // Why: rig drifts off the right edge so the comparison table stays calm.
      const whyPlace = placeAt(vw * 1.36, vh * 0.32, vw * 0.26, vh * 0.42, camHero);
      const whyCfg = cfg(whyPlace, { x: 0.83, y: 0.6, scale: 0.78, bright: 0.92 });
      whyCfg.rotY = 0.55;

      // How: right column of the how grid; sticky HUD stays on the same side.
      const howRect = howGrid.getBoundingClientRect();
      const howCenterX = howRect.left + howRect.width * 0.742;
      const howPlace = placeAt(howCenterX, vh * 0.5, howRect.width * 0.45, vh * 0.72, 9.15);
      const howCfg = cfg(howPlace, { x: 0.68, y: 0.59, scale: 0.72, bright: 0.92 });
      howCfg.rotY = -0.12;
      howCfg.rotX = 0.02;

      // Lab: right column of the lab grid, slightly closer.
      const labRect = labGrid.getBoundingClientRect();
      const labCenterX = labRect.left + labRect.width * 0.742;
      const labPlace = placeAt(labCenterX, vh * 0.5, labRect.width * 0.45, vh * 0.72, 8.95);
      const labCfg = cfg(labPlace, { x: 0.7, y: 0.6, scale: 0.72, bright: 0.92 });
      labCfg.rotY = 0.12;
      labCfg.rotX = 0.02;

      chapterConfigs = [heroCfg, whyCfg, howCfg, labCfg];

      const anchorOf = (el) => {
        const r = el.getBoundingClientRect();
        const center = r.top + scrollY + r.height / 2;
        return Math.max(0, center - vh / 2);
      };
      const a1 = Math.max(1, anchorOf(whyEl));
      const a2 = Math.max(a1 + 1, anchorOf(howEl));
      const a3 = Math.max(a2 + 1, anchorOf(labEl));
      anchors = [0, a1, a2, a3];
    }

    // Chapter order is fixed to match the DOM.
    activeChapters = heroNames;

    /* ---------------- State ---------------- */

    const blank = {
      x: 0, y: 0, z: 0, scale: 0.5, rotY: 0, rotX: 0, camZ: 9.2,
      planetX: 0.68, planetY: 0.55, planetScale: 0.92, planetBright: 1
    };
    const cur = Object.assign({}, blank);
    const raw = Object.assign({}, blank);
    const keys = Object.keys(blank);
    let initializedState = false;

    let pointerX = 0;
    let pointerY = 0;
    let pointerTargetX = 0;
    let pointerTargetY = 0;
    let pointerSmoothX = 0;
    let pointerSmoothY = 0;

    let phoneGlow = 0;
    let appGlow = 0;
    let speakerGlow = 0;
    let labGain = 1;
    let labMute = 0;
    let extraTime = 0;
    let hudIndex = -1;
    let tContinuous = 0;

    const damp = (current, target, lambda, dt) => current + (target - current) * (1 - Math.exp(-lambda * dt));
    const motionOff = () => reduceMotion.matches || ui.motionPaused === true;

    function smoothstep(e0, e1, x) {
      const t = Math.max(0, Math.min(1, (x - e0) / (e1 - e0)));
      return t * t * (3 - 2 * t);
    }

    function updateTargets(scrollY) {
      if (chapterConfigs.length < 4) return;
      let idx = 0;
      while (idx < 3 && scrollY > anchors[idx + 1]) idx++;
      if (idx >= 3) {
        const lastCfg = chapterConfigs[3];
        for (const k of keys) raw[k] = lastCfg[k];
        tContinuous = 3;
        return;
      }
      const next = idx + 1;
      const span = Math.max(1, anchors[next] - anchors[idx]);
      const localLinear = Math.max(0, Math.min(1, (scrollY - anchors[idx]) / span));
      const local = smoothstep(0, 1, localLinear);
      const a = chapterConfigs[idx];
      const b = chapterConfigs[next];
      for (const k of keys) raw[k] = a[k] + (b[k] - a[k]) * local;
      tContinuous = idx + localLinear;
    }

    /* ---------------- Resize, adaptive DPR, loop state ---------------- */

    function applyDpr() {
      renderer.setPixelRatio(dpr);
      renderer.setSize(vw, vh, false);
      shared.uPointScale.value = dpr * Math.max(0.7, Math.min(1.6, vh / 900));
    }

    function measureAndResize() {
      vw = Math.max(1, window.innerWidth);
      vh = Math.max(1, window.innerHeight);
      aspect = vw / vh;

      if (vw < 1024) {
        mode = "lite";
        stopLoop();
        active = false;
        root.classList.remove("has-3d", "is-story-active");
        return;
      }

      const returningFromNarrow = mode === "lite";
      mode = "full";
      maxDpr = 2;
      const deviceDpr = window.devicePixelRatio || 1;
      dpr = Math.max(0.75, Math.min(deviceDpr, maxDpr));
      frameSamples = 0;
      frameAccum = 0;
      skipFrames = 26;
      applyDpr();
      camera.aspect = aspect;
      camera.updateProjectionMatrix();
      bgUniforms.uRes.value.set(vw * dpr, vh * dpr);
      computeConfigs();
      if (!initializedState) {
        updateTargets(window.scrollY || 0);
        for (const k of keys) cur[k] = raw[k];
        initializedState = true;
      } else {
        updateTargets(window.scrollY || 0);
      }
      if (returningFromNarrow) {
        update(0);
        renderScene();
        root.classList.add("has-3d");
      }
    }

    let resizeQueued = false;

    /* ---------------- Active / loop management ---------------- */

    let active = false;
    let running = false;
    let rafId = 0;
    let lastTime = 0;
    let elapsed = 0;
    let frameSamples = 0;
    let frameAccum = 0;
    let skipFrames = 26;
    let refreshFloor = 0;

    function computeActive() {
      if (mode !== "full") return false;
      if (!appEl) return true;
      return appEl.getBoundingClientRect().top > 110;
    }

    function stopLoop() {
      running = false;
      if (rafId) {
        window.cancelAnimationFrame(rafId);
        rafId = 0;
      }
    }

    function startLoop() {
      if (running || contextLost) return;
      running = true;
      lastTime = performance.now();
      frameSamples = 0;
      frameAccum = 0;
      skipFrames = 26;
      refreshFloor = 0;
      rafId = window.requestAnimationFrame(frame);
    }

    handleContextLost = () => {
      stopLoop();
      active = false;
    };

    function syncPlayback() {
      const want = mode === "full" && computeActive() && !document.hidden && !contextLost;
      const prev = active;
      active = want;
      root.classList.toggle("is-story-active", want);
      if (motionOff()) {
        stopLoop();
        if (want && !prev) renderOnce();
        return;
      }
      if (want) startLoop();
      else stopLoop();
    }

    let scrollSyncQueued = false;
    function requestScrollSync() {
      if (scrollSyncQueued) return;
      scrollSyncQueued = true;
      window.requestAnimationFrame(() => {
        scrollSyncQueued = false;
        syncPlayback();
      });
    }

    /* ---------------- Update + render ---------------- */

    function update(dt) {
      const time = elapsed;
      const scrollY = window.scrollY || 0;
      updateTargets(scrollY);

      const lambda = motionOff() ? 1000 : 4.6;
      for (const k of keys) cur[k] = damp(cur[k], raw[k], lambda, dt);

      // How-chapter focus weight from continuous chapter position.
      const howWeight = Math.max(0, 1 - Math.abs(tContinuous - 2));
      const step = Math.max(0, Math.min(2, Number(ui.step) || 0));
      const targetPhone = howWeight * (step === 0 ? 1 : 0);
      const targetApp = howWeight * (step === 1 ? 1 : 0);
      const targetSpeaker = howWeight * (step === 2 ? 1 : 0);

      if (motionOff()) {
        phoneGlow = targetPhone;
        appGlow = targetApp;
        speakerGlow = targetSpeaker;
      } else {
        phoneGlow = damp(phoneGlow, targetPhone, 5, dt);
        appGlow = damp(appGlow, targetApp, 5, dt);
        speakerGlow = damp(speakerGlow, targetSpeaker, 5, dt);
      }

      const uiGain = Math.max(0, Math.min(1, Number(ui.gain)));
      const uiMute = ui.muted ? 1 : 0;
      if (motionOff()) {
        labGain = uiGain;
        labMute = uiMute;
      } else {
        labGain = damp(labGain, uiGain, 6, dt);
        labMute = damp(labMute, uiMute, 9, dt);
      }
      const level = labGain * (1 - labMute);

      // Pointer smoothing.
      const pLambda = motionOff() ? 1000 : 3.2;
      pointerSmoothX = damp(pointerSmoothX, pointerTargetX, pLambda, dt);
      pointerSmoothY = damp(pointerSmoothY, pointerTargetY, pLambda, dt);

      // Camera.
      camera.position.set(pointerSmoothX * 0.22, pointerSmoothY * 0.14, cur.camZ);
      camera.lookAt(0, 0, 0);

      // Rig transform.
      rigGroup.position.set(cur.x, cur.y, cur.z);
      rigGroup.scale.setScalar(cur.scale);
      rigGroup.rotation.set(cur.rotX + pointerSmoothY * 0.03, cur.rotY + pointerSmoothX * 0.08, 0);

      // Shared uniforms.
      shared.uTime.value = time;
      shared.uFlowTime.value = extraTime + time * (0.55 + 0.65 * labGain) * (1 - labMute * 0.85);
      shared.uLevel.value = labGain;
      shared.uMute.value = labMute;
      shared.uPhoneHighlight.value = phoneGlow;
      shared.uAppHighlight.value = appGlow;
      shared.uSpeakerHighlight.value = speakerGlow;

      const ribbonEnergy = (0.26 + 0.82 * labGain) * (1 - labMute * 0.9) + 0.14 * Math.max(phoneGlow, appGlow, speakerGlow);
      ribbonUniforms.forEach((uniforms) => {
        uniforms.uIntensity.value = ribbonEnergy;
      });
      sparkUniforms.forEach((uniforms) => {
        uniforms.uIntensity.value = ribbonEnergy;
      });

      // Phone highlight lift.
      phoneGroup.position.set(PHONE_BASE.x, PHONE_BASE.y, PHONE_BASE.z + phoneGlow * 0.2);
      phoneGroup.scale.setScalar(1 + phoneGlow * 0.025);
      phoneHalo.material.opacity = 0.22 + 0.42 * phoneGlow + 0.12 * level;

      // App window highlight lift.
      appGroup.position.set(APP_BASE.x, APP_BASE.y + appGlow * 0.02, APP_BASE.z + appGlow * 0.17);
      appGroup.scale.setScalar(1 + appGlow * 0.022);
      appHalo.material.opacity = 0.14 + 0.34 * appGlow + 0.08 * level;

      // Speaker glow + expanding rings.
      speakerGroup.scale.setScalar(1 + speakerGlow * 0.03);
      const speakerEnergy = (0.25 + 0.75 * level) * (1 - labMute * 0.92);
      speakerHalo.material.opacity = 0.12 + 0.25 * speakerEnergy + 0.3 * speakerGlow;
      speakerAccentMat.color.setRGB(
        0.55 + 0.5 * speakerEnergy + 0.35 * speakerGlow,
        0.78 + 0.55 * speakerEnergy + 0.3 * speakerGlow,
        0.92 + 0.5 * speakerEnergy + 0.2 * speakerGlow
      );
      soundWaves.forEach((ring, index) => {
        const phase = ((time * 0.42 * (0.55 + 0.65 * labGain) + index / 3) % 1 + 1) % 1;
        const s = 1 + phase * 1.75;
        ring.scale.set(s, s, 1);
        ring.material.opacity = Math.pow(1 - phase, 1.7) * 0.52 * Math.max(speakerEnergy, speakerGlow * 0.7);
      });

      // Orbiting satellite.
      satellitePivot.rotation.y = time * 0.22;
      satellitePivot.rotation.z = -0.3;
      satellite.rotation.y = time * 0.8;

      // Backdrop uniforms.
      bgUniforms.uTime.value = time;
      bgUniforms.uPointer.value.set(pointerSmoothX, pointerSmoothY);
      bgUniforms.uPlanet.value.set(cur.planetX, cur.planetY, cur.planetScale);
      bgUniforms.uPlanetBright.value = cur.planetBright;
    }

    function renderScene() {
      renderer.info.reset();
      renderer.clear(true, true, true);
      renderer.render(bgScene, bgCamera);
      renderer.clearDepth();
      renderer.render(scene, camera);
    }

    function renderOnce() {
      if (contextLost) return;
      updateTargets(window.scrollY || 0);
      update(0);
      renderScene();
    }

    function adaptQuality(dtMs) {
      if (skipFrames > 0) {
        skipFrames--;
        return;
      }
      if (!(dtMs > 0)) return;
      const sample = Math.min(dtMs, 100);
      refreshFloor = refreshFloor > 0 ? Math.min(refreshFloor, sample) : sample;
      frameAccum += sample;
      frameSamples++;
      if (frameSamples < 46) return;
      const avg = frameAccum / frameSamples;
      frameAccum = 0;
      frameSamples = 0;
      // Compare against the display's own pace so 30 Hz battery-saver rAF does not look like lag.
      const threshold = Math.max(24.5, Math.min(refreshFloor, 40) * 1.45);
      if (avg > threshold && dpr > 0.78) {
        dpr = Math.max(0.75, Math.round((dpr - 0.25) * 100) / 100);
        applyDpr();
        skipFrames = 22;
      }
    }

    function frame(now) {
      if (!running) return;
      const rawDt = (now - lastTime) / 1000;
      lastTime = now;
      const dt = Math.max(0.001, Math.min(0.05, rawDt));
      elapsed += dt;
      adaptQuality(rawDt * 1000);
      update(dt);
      renderScene();
      rafId = window.requestAnimationFrame(frame);
    }

    /* ---------------- Events ---------------- */

    window.addEventListener(
      "pointermove",
      (event) => {
        if (event.pointerType === "touch") return;
        pointerTargetX = (event.clientX / window.innerWidth) * 2 - 1;
        pointerTargetY = -((event.clientY / window.innerHeight) * 2 - 1);
        pointerTargetX = Math.max(-1, Math.min(1, pointerTargetX));
        pointerTargetY = Math.max(-1, Math.min(1, pointerTargetY));
      },
      { passive: true }
    );
    window.addEventListener("pointerleave", () => {
      pointerTargetX = 0;
      pointerTargetY = 0;
    });

    window.addEventListener("resize", () => {
      if (resizeQueued) return;
      resizeQueued = true;
      window.requestAnimationFrame(() => {
        resizeQueued = false;
        const wasNarrow = mode === "lite";
        measureAndResize();
        syncPlayback();
        if (active && motionOff()) renderOnce();
        if (wasNarrow && mode === "full") {
          window.setTimeout(() => {
            measureAndResize();
            syncPlayback();
          }, 80);
        }
      });
    });
    window.addEventListener("orientationchange", () =>
      window.setTimeout(() => {
        measureAndResize();
        syncPlayback();
        if (active && motionOff()) renderOnce();
      }, 180)
    );

    window.addEventListener("scroll", requestScrollSync, { passive: true });

    document.addEventListener("visibilitychange", () => {
      if (document.hidden) {
        stopLoop();
        root.classList.remove("is-story-active");
      } else {
        syncPlayback();
        if (motionOff() && active) renderOnce();
      }
    });

    const labInputs = [document.getElementById("gain"), document.getElementById("mute-toggle")].filter(Boolean);
    labInputs.forEach((el) => {
      const evt = el.type === "range" ? "input" : "click";
      el.addEventListener(evt, () => {
        // Wait one frame so app.js has already updated window.AudrivaUI.
        window.requestAnimationFrame(() => {
          if (motionOff() && active) {
            extraTime += 0.04;
            renderOnce();
          } else if (!running) {
            extraTime += 0.04;
          }
        });
      });
    });

    const motionListener = () => {
      if (motionOff()) {
        stopLoop();
        if (active) renderOnce();
      } else if (active) {
        startLoop();
      }
    };
    if (typeof reduceMotion.addEventListener === "function") reduceMotion.addEventListener("change", motionListener);
    else if (typeof reduceMotion.addListener === "function") reduceMotion.addListener(motionListener);
    window.addEventListener("audriva:motion", motionListener);

    /* ---------------- Boot ---------------- */

    measureAndResize();
    update(0);
    try {
      if (renderer.compile) renderer.compile(scene, camera);
    } catch (err) {
      /* precompile is an optimisation only */
    }
    renderScene();

    active = computeActive() && !document.hidden && !contextLost;
    root.classList.toggle("is-story-active", active);

    // Reveal the canvas only after one clean frame exists; the hero poster handles LCP.
    window.requestAnimationFrame(() => {
      root.classList.add("has-3d");
      if (active) {
        if (motionOff()) renderOnce();
        else startLoop();
      }
    });

    if (document.fonts && document.fonts.ready) {
      document.fonts.ready.then(() => {
        window.setTimeout(() => {
          computeConfigs();
          if (!running && active) {
            updateTargets(window.scrollY || 0);
            update(0);
            renderScene();
          }
        }, 40);
      });
    }

    window.addEventListener("load", () => {
      window.setTimeout(() => {
        computeConfigs();
        syncPlayback();
        if (!running && active) {
          updateTargets(window.scrollY || 0);
          update(0);
          renderScene();
        }
      }, 60);
    });

    window.__audriva3d = {
      ready: true,
      getInfo() {
        return {
          mode,
          active,
          running,
          dpr,
          width: vw,
          height: vh,
          calls: renderer.info.render.calls,
          triangles: renderer.info.render.triangles,
          geometries: renderer.info.memory.geometries,
          textures: renderer.info.memory.textures,
          programs: renderer.info.programs ? renderer.info.programs.length : 0,
          anchors: anchors.slice(),
          chapter: tContinuous
        };
      },
      setDpr(value) {
        dpr = Math.max(0.5, Math.min(3, Number(value) || 1));
        applyDpr();
        if (!running) renderOnce();
      },
      stepToChapter(index) {
        const i = Math.max(0, Math.min(3, Number(index) || 0));
        computeConfigs();
        window.scrollTo(0, anchors[i] || 0);
      }
    };
  }
}

// Boot after first paint so the hero copy + poster win the LCP race.
function scheduleBoot() {
  whenIdle(() => {
    start();
  });
}

if (document.readyState === "complete") scheduleBoot();
else window.addEventListener("load", scheduleBoot, { once: true });
