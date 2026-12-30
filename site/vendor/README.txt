Three.js vendor bundle
======================

File: three.min.js
Source: three@0.188.0 (MIT, see THREE-LICENSE.txt)
Raw size: ~605 KB, gzip: ~149 KB.

Why this is a custom bundle instead of three.module.js + three.core.js:
- Three r186+ no longer ships minified builds. The raw ES modules are about
  2.1 MB (about 435 KB gzip) because they keep every export.
- three.min.js is minified and tree-shaken to the symbols the Audriva stage uses.
  It is still a plain ES module and keeps the Three.js MIT license header.

How to rebuild (from a machine with Node and npm):

  1. Save the official package somewhere:
       npm install three@0.188.0
  2. Create entry.js with only the exports scene.js needs:

       export {
         ACESFilmicToneMapping, AdditiveBlending, BoxGeometry, BufferAttribute,
         BufferGeometry, CanvasTexture, CatmullRomCurve3, Color, CylinderGeometry,
         DirectionalLight, DoubleSide, EdgesGeometry, ExtrudeGeometry, FrontSide,
         Group, HemisphereLight, LineBasicMaterial, LineLoop, LineSegments,
         LinearFilter, LinearMipmapLinearFilter, Mesh, MeshBasicMaterial,
         MeshPhysicalMaterial, MeshStandardMaterial, NoColorSpace, OrthographicCamera,
         PMREMGenerator, PerspectiveCamera, PlaneGeometry, PointLight, Points,
         RingGeometry, SRGBColorSpace, Scene, ShaderMaterial, Shape, SphereGeometry,
         Sprite, SpriteMaterial, TextureLoader, TorusGeometry, TubeGeometry,
         Vector2, Vector3, WebGLRenderer
       } from './node_modules/three/build/three.module.js';

  3. Run:
       npx esbuild entry.js --bundle --format=esm --minify --target=es2020 --legal-comments=inline --outfile=three.min.js

If scene.js starts using another Three export, add it to the list and rebuild.
