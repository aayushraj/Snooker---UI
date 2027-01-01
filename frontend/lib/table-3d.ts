import * as T from "three"
import { RoomEnvironment } from "three/examples/jsm/environments/RoomEnvironment.js"

/*
 * The 3D table on the customer's phone: a picture to play with, not a record of the real game.
 * Positions on the table use a 400 x 220 grid, the same as the flat drawing. One metre is one unit in the scene.
 */
export type TableView = "side" | "corner" | "player" | "above"
type Point = [number, number]
type Placed = [color: string, x: number, y: number]
interface Ball {
  color: string
  x: number
  y: number
  vx: number
  vy: number
  mesh: T.Mesh
}
interface Pose {
  around: number
  up: number
  distance: number
  target: T.Vector3
  fit: number // how much the camera steps back on a narrow screen
}

const SCALE = 0.0105
const TOP = 0.86
const BALL = 5.6
const px = (x: number) => (x - 200) * SCALE
const pz = (y: number) => (y - 110) * SCALE
const CLOTH = "#0a4a35"
const BACKGROUND = "#0a0d16"
const ballColors: Record<string, number> = {
  red: 0xb01818, yellow: 0xf0c020, green: 0x0c7a45, brown: 0x6d3a16, blue: 0x1c56c4, pink: 0xf08fae, black: 0x0c0d10, white: 0xf8f3e4,
}
const POCKETS: Point[] = [[27, 27], [200, 21], [373, 27], [27, 193], [200, 199], [373, 193]]
const SPOTS: Placed[] = [["yellow", 102, 142], ["green", 102, 78], ["brown", 102, 110], ["blue", 200, 110], ["pink", 278, 110], ["black", 346, 110]]
const RACKED: Placed[] = [["white", 88, 122], ...SPOTS]
for (let row = 0; row < 5; row++) for (let i = 0; i <= row; i++) RACKED.push(["red", 290 + row * 10, 110 + (i - row / 2) * 11.5])
const IN_PLAY: Placed[] = [
  ["white", 128, 152], ["red", 76, 62], ["red", 90, 166], ["red", 312, 62], ["red", 330, 150], ["red", 262, 168], ["red", 166, 70],
  ["red", 236, 92], ["blue", 218, 128], ["black", 346, 110], ["pink", 290, 104], ["yellow", 148, 110], ["brown", 102, 110],
]

const pose = (view: TableView): Pose => {
  const [around, up, distance, target, fit] = (
    {
      side: [0.3, 0.2, 6.9, [0, 1, -0.2], 1],
      corner: [0.86, 0.5, 6.1, [0, 0.72, -0.2], 1],
      player: [-1.571, 0.36, 5.1, [0.25, 0.85, -0.1], 0.25],
      above: [1.571, 1.5, 10.9, [0.14, 0.8, -0.2], 0],
    } as const
  )[view]
  return { around, up, distance, target: new T.Vector3(...target), fit }
}

const material = (color: T.ColorRepresentation, options: T.MeshStandardMaterialParameters = {}) => new T.MeshStandardMaterial({ color, roughness: 0.6, ...options })

function mesh(geometry: T.BufferGeometry, mat: T.Material, x = 0, y = 0, z = 0) {
  const m = new T.Mesh(geometry, mat)
  m.position.set(x, y, z)
  m.castShadow = m.receiveShadow = true
  return m
}

/** A flat shape from grid points, given height. */
function slab(points: Point[], height: number, mat: T.Material, y: number, hole?: Point[], bevel = 0) {
  const draw = <P extends T.Path>(list: Point[], path: P) => {
    list.forEach(([x, z], i) => (i ? path.lineTo(px(x), -pz(z)) : path.moveTo(px(x), -pz(z))))
    path.closePath()
    return path
  }
  const shape = draw(points, new T.Shape())
  if (hole) shape.holes.push(draw(hole, new T.Path()))
  const geometry = new T.ExtrudeGeometry(shape, { depth: height - bevel * 2, bevelEnabled: bevel > 0, bevelSize: bevel, bevelThickness: bevel, bevelSegments: 3 })
  geometry.rotateX(-Math.PI / 2)
  geometry.translate(0, y + bevel, 0)
  return mesh(geometry, mat)
}

const lathe = (profile: Point[], segments: number) => new T.LatheGeometry(profile.map(([r, y]) => new T.Vector2(r, y)), segments)

function clothTexture() {
  const canvas = document.createElement("canvas")
  canvas.width = 1424
  canvas.height = 704
  const c = canvas.getContext("2d")!
  c.fillStyle = CLOTH
  c.fillRect(0, 0, 1424, 704)
  for (let i = 0; i < 26000; i++) {
    c.fillStyle = i % 2 ? "rgba(255,255,255,.035)" : "rgba(0,0,0,.05)"
    c.fillRect(Math.random() * 1424, Math.random() * 704, 2, 2)
  }
  c.strokeStyle = "rgba(255,255,255,.6)"
  c.lineWidth = 3
  c.beginPath()
  c.moveTo(320, 44)
  c.lineTo(320, 660)
  c.stroke()
  c.beginPath()
  c.arc(320, 352, 128, Math.PI / 2, Math.PI * 1.5)
  c.stroke()
  c.fillStyle = "rgba(255,255,255,.7)"
  for (const [, x, y] of SPOTS) {
    c.beginPath()
    c.arc((x - 22) * 4, (y - 22) * 4, 5, 0, 7)
    c.fill()
  }
  const texture = new T.CanvasTexture(canvas)
  texture.colorSpace = T.SRGBColorSpace
  texture.anisotropy = 8
  return texture
}

function buildTable() {
  const table = new T.Group()
  const wood = new T.MeshPhysicalMaterial({ color: 0x3a1a0c, roughness: 0.32, clearcoat: 1, clearcoatRoughness: 0.12 })
  const brass = material(0xd8aa55, { metalness: 1, roughness: 0.25 })
  const dark = material(0x030303, { roughness: 0.95 })
  const felt = material(CLOTH, { roughness: 0.95, envMapIntensity: 0.35 })

  const outline: Point[] = []
  for (const [x, y, from] of [[386, 206, 0], [14, 206, 90], [14, 14, 180], [386, 14, 270]])
    for (let i = 0; i <= 6; i++) {
      const angle = ((from + i * 15) * Math.PI) / 180
      outline.push([x + 14 * Math.cos(angle), y + 14 * Math.sin(angle)])
    }
  table.add(slab(outline, 0.1, wood, TOP - 0.03, [[24, 24], [376, 24], [376, 196], [24, 196]], 0.012))
  table.add(mesh(new T.BoxGeometry(384 * SCALE, 0.26, 204 * SCALE), wood, 0, TOP - 0.17, 0))
  table.add(mesh(new T.BoxGeometry(386 * SCALE, 0.018, 206 * SCALE), brass, 0, TOP - 0.1, 0))

  const bed = mesh(new T.PlaneGeometry(356 * SCALE, 176 * SCALE), new T.MeshStandardMaterial({ map: clothTexture(), roughness: 0.95, envMapIntensity: 0.35 }), 0, TOP, 0)
  bed.rotation.x = -Math.PI / 2
  bed.castShadow = false
  table.add(bed)

  const cushions: Point[][] = [
    [[40, 22], [187, 22], [181, 33], [51, 33]],
    [[213, 22], [360, 22], [349, 33], [219, 33]],
    [[40, 198], [187, 198], [181, 187], [51, 187]],
    [[213, 198], [360, 198], [349, 187], [219, 187]],
    [[22, 40], [22, 180], [33, 169], [33, 51]],
    [[378, 40], [378, 180], [367, 169], [367, 51]],
  ]
  for (const cushion of cushions) table.add(slab(cushion, 0.062, felt, TOP))

  for (const [x, y] of POCKETS) {
    table.add(mesh(new T.CylinderGeometry(0.118, 0.1, 0.075, 28), dark, px(x), TOP + 0.036, pz(y)))
    const ring = mesh(new T.TorusGeometry(0.122, 0.011, 10, 36), brass, px(x), TOP + 0.073, pz(y))
    ring.rotation.x = Math.PI / 2
    table.add(ring)
  }

  const leg = lathe([[0.075, 0], [0.1, 0.03], [0.085, 0.08], [0.06, 0.14], [0.085, 0.24], [0.115, 0.34], [0.08, 0.44], [0.12, 0.5], [0.12, 0.6]], 24)
  for (const x of [-1.78, -0.6, 0.6, 1.78])
    for (const z of [-0.86, 0.86]) {
      table.add(mesh(leg, wood, x, 0, z))
      table.add(mesh(new T.CylinderGeometry(0.084, 0.084, 0.02, 20), brass, x, 0.012, z))
    }
  return table
}

type Spot3 = [number, number, number]

/** A rounded arm or leg part between two points. */
function limb(from: Spot3, to: Spot3, r1: number, r2: number, mat: T.Material) {
  const a = new T.Vector3(...from)
  const along = new T.Vector3(...to).sub(a)
  const tube = mesh(new T.CylinderGeometry(r2, r1, along.length(), 16), mat)
  tube.position.copy(a).addScaledVector(along, 0.5)
  tube.quaternion.setFromUnitVectors(new T.Vector3(0, 1, 0), along.normalize())
  return new T.Group().add(tube, mesh(new T.SphereGeometry(r1, 16, 12), mat, ...from), mesh(new T.SphereGeometry(r2, 16, 12), mat, ...to))
}

function buildPlayer(look: { skin: number; vest: number; hair: number; long?: boolean }) {
  const person = new T.Group()
  const skin = material(look.skin, { roughness: 0.55 })
  const shirt = material(0xf1f3f8, { roughness: 0.8 })
  const vest = material(look.vest, { roughness: 0.55 })
  const trousers = material(0x14161d, { roughness: 0.75 })
  const hair = material(look.hair, { roughness: 0.7 })
  const black = material(0x08090c, { roughness: 0.25 })

  for (const side of [-1, 1]) {
    person.add(limb([side * 0.1, 0.9, 0], [side * 0.12, 0.48, 0.02], 0.092, 0.066, trousers), limb([side * 0.12, 0.48, 0.02], [side * 0.13, 0.09, 0], 0.066, 0.05, trousers))
    const shoe = mesh(new T.SphereGeometry(0.075, 18, 12), black, side * 0.135, 0.045, 0.06)
    shoe.scale.set(0.75, 0.6, 1.75)
    const bow = mesh(new T.ConeGeometry(0.028, 0.055, 12), black, side * 0.027, 1.455, 0.106)
    bow.rotation.z = (side * Math.PI) / 2
    person.add(shoe, bow, mesh(new T.SphereGeometry(0.011, 10, 8), black, side * 0.036, 1.682, 0.11), mesh(new T.SphereGeometry(0.022, 10, 8), skin, side * 0.093, 1.655, 0.01))
  }
  const body = mesh(lathe([[0, 0.86], [0.15, 0.87], [0.158, 0.95], [0.142, 1.08], [0.165, 1.24], [0.178, 1.36], [0.15, 1.44], [0.07, 1.49], [0, 1.5]], 32), vest)
  body.scale.z = 0.68
  const front = mesh(new T.ConeGeometry(0.075, 0.3, 3), shirt, 0, 1.32, 0.088)
  front.rotation.set(Math.PI - 0.1, 0, 0)
  front.scale.z = 0.35
  const head = mesh(new T.SphereGeometry(0.108, 28, 22), skin, 0, 1.66, 0.012)
  head.scale.set(0.86, 1.16, 0.98)
  const nose = mesh(new T.ConeGeometry(0.016, 0.045, 8), skin, 0, 1.65, 0.118)
  nose.rotation.x = -0.35
  const top = mesh(new T.SphereGeometry(0.114, 28, 16, 0, Math.PI * 2, 0, Math.PI * 0.52), hair, 0, 1.69, -0.006)
  top.scale.set(0.92, 1.05, 1)
  top.rotation.x = -0.32
  person.add(body, front, limb([0, 1.45, 0], [0, 1.56, 0.005], 0.055, 0.05, skin), head, nose, top)
  if (look.long) {
    const back = mesh(new T.SphereGeometry(0.1, 20, 16), hair, 0, 1.58, -0.065)
    back.scale.set(0.9, 1.5, 0.55)
    person.add(back)
  }
  // One hand holds the cue, the other arm hangs.
  person.add(
    limb([-0.18, 1.39, 0], [-0.29, 1.14, 0.06], 0.06, 0.046, shirt),
    limb([-0.29, 1.14, 0.06], [-0.33, 1.2, 0.26], 0.046, 0.034, shirt),
    mesh(new T.SphereGeometry(0.045, 16, 12), skin, -0.335, 1.215, 0.3),
    limb([0.18, 1.39, 0], [0.245, 1.12, -0.02], 0.06, 0.046, shirt),
    limb([0.245, 1.12, -0.02], [0.25, 0.9, 0.06], 0.046, 0.032, shirt),
    mesh(new T.SphereGeometry(0.043, 16, 12), skin, 0.25, 0.85, 0.075),
  )
  const cue = new T.Group().add(
    mesh(new T.CylinderGeometry(0.009, 0.014, 1, 12), material(0xe2b979, { roughness: 0.3 }), 0, 1.02, 0),
    mesh(new T.CylinderGeometry(0.014, 0.019, 0.5, 12), material(0x1a0d08, { roughness: 0.25 }), 0, 0.27, 0),
    mesh(new T.CylinderGeometry(0.008, 0.009, 0.02, 12), material(0x3f9ce8), 0, 1.53, 0),
  )
  cue.position.set(-0.335, 0.02, 0.31)
  cue.rotation.z = 0.03
  return person.add(cue)
}

export interface Table3D {
  view(view: TableView): void
  /** Balls set up for a new game, or spread as in a running one. */
  setBalls(inPlay: boolean): void
  practiceShot(): void
  destroy(): void
}

/** Draws into the canvas, filling its parent. Throws when the phone cannot show 3D. Draws only while something moves. */
export function createTable3D(canvas: HTMLCanvasElement, options: { view: TableView; inPlay: boolean; onTurned: () => void }): Table3D {
  const host = canvas.parentElement!
  const renderer = new T.WebGLRenderer({ canvas, antialias: true })
  const stillness = matchMedia("(prefers-reduced-motion: reduce)")
  renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2))
  renderer.shadowMap.enabled = true
  renderer.toneMapping = T.ACESFilmicToneMapping
  renderer.toneMappingExposure = 1.15

  const scene = new T.Scene()
  const fog = new T.Fog(BACKGROUND, 7.5, 13)
  scene.background = new T.Color(BACKGROUND)
  scene.fog = fog
  const generator = new T.PMREMGenerator(renderer)
  const room = new RoomEnvironment()
  const reflections = generator.fromScene(room, 0.04)
  room.dispose()
  generator.dispose()
  scene.environment = reflections.texture
  scene.environmentIntensity = 0.38
  const camera = new T.PerspectiveCamera(36, 1, 0.1, 40)

  scene.add(buildTable())
  const floor = mesh(new T.CircleGeometry(12, 64), material(0x141a2a, { roughness: 0.38, metalness: 0.25 }))
  floor.rotation.x = -Math.PI / 2
  floor.castShadow = false
  scene.add(floor)
  for (const [radius, color, width] of [[3.25, 0x4aa8ff, 0.022], [3.42, 0xd8aa55, 0.008]]) {
    const ring = new T.Mesh(new T.RingGeometry(radius, radius + width, 128), new T.MeshBasicMaterial({ color }))
    ring.rotation.x = -Math.PI / 2
    ring.position.y = 0.004
    scene.add(ring)
  }

  const lamps = new T.Group()
  const shade = material(0x11141c, { metalness: 0.8, roughness: 0.3, side: T.DoubleSide })
  const cord = material(0x8a6a35, { metalness: 1, roughness: 0.3 })
  const glow = new T.MeshBasicMaterial({ color: 0xfff0cf })
  for (const x of [-1.15, 0, 1.15]) {
    const disc = new T.Mesh(new T.CircleGeometry(0.27, 40), glow)
    disc.rotation.x = Math.PI / 2
    disc.position.set(x, 2.335, 0)
    lamps.add(disc, mesh(new T.CylinderGeometry(0.1, 0.3, 0.2, 40, 1, true), shade, x, 2.42, 0), mesh(new T.CylinderGeometry(0.008, 0.008, 2, 8), cord, x, 3.5, 0))
  }
  lamps.traverse((o) => (o.castShadow = false))
  scene.add(lamps)

  const key = new T.SpotLight(0xfff1d6, 50, 9, 0.98, 0.65, 2)
  key.position.set(0, 4.1, 0.2)
  key.target.position.set(0, 0.8, 0)
  key.castShadow = true
  key.shadow.mapSize.set(2048, 2048)
  key.shadow.bias = -0.0006
  key.shadow.normalBias = 0.02
  key.shadow.radius = 5
  scene.add(key, key.target)
  for (const [color, power, x, y, z] of [[0x4a9dff, 70, -5.5, 3, -3.5], [0xffb765, 55, 5.5, 2.6, -3], [0xcfe0ff, 42, 1.5, 2.8, 6.2]]) {
    const light = new T.SpotLight(color, power, 14, 0.7, 0.8, 2)
    light.position.set(x, y, z)
    light.target.position.set(0, 1.1, 0)
    scene.add(light, light.target)
  }

  const first = buildPlayer({ skin: 0xa9714b, vest: 0x1e3f86, hair: 0x120c09 })
  first.position.set(-1.1, 0, -1.62)
  first.rotation.y = 0.22
  const second = buildPlayer({ skin: 0xc48a62, vest: 0x7c1f33, hair: 0x1d120c, long: true })
  second.position.set(1.05, 0, -1.6)
  second.rotation.y = -0.25
  scene.add(first, second)

  const ballGeometry = new T.SphereGeometry(BALL * SCALE, 32, 24)
  const ballMaterials = Object.fromEntries(
    Object.entries(ballColors).map(([name, color]) => [name, new T.MeshPhysicalMaterial({ color, roughness: 0.12, clearcoat: 1, clearcoatRoughness: 0.04, envMapIntensity: 1.6 })]),
  )
  let balls: Ball[] = []
  let moving = false
  function place(list: Placed[]) {
    for (const ball of balls) scene.remove(ball.mesh)
    balls = list.map(([color, x, y]) => {
      const m = mesh(ballGeometry, ballMaterials[color], px(x), TOP + BALL * SCALE, pz(y))
      scene.add(m)
      return { color, x, y, vx: 0, vy: 0, mesh: m }
    })
    moving = false
  }
  place(options.inPlay ? IN_PLAY : RACKED)

  const at = pose(options.view)
  let goal: Pose | null = null
  let frame = 0
  let last = 0
  let slowFrames = 0
  let drag: { x: number; y: number } | null = null

  function draw() {
    const distance = at.distance * (1 + (Math.max(1, 1.02 / camera.aspect) - 1) * at.fit)
    const flat = distance * Math.cos(at.up)
    camera.position.set(at.target.x + flat * Math.sin(at.around), at.target.y + distance * Math.sin(at.up), at.target.z + flat * Math.cos(at.around))
    camera.lookAt(at.target)
    fog.near = distance + 1.5
    fog.far = distance + 8
    lamps.visible = at.up < 0.3 // from higher up they would hide the table
    renderer.render(scene, camera)
  }

  function roll(seconds: number) {
    const steps = 4
    const h = seconds / steps
    for (let step = 0; step < steps; step++) {
      const potted = new Set<Ball>()
      for (const b of balls) {
        b.x += b.vx * h
        b.y += b.vy * h
        const friction = Math.exp(-0.75 * h)
        b.vx *= friction
        b.vy *= friction
        if (Math.hypot(b.vx, b.vy) < 4) b.vx = b.vy = 0
        if (POCKETS.some(([x, y]) => Math.hypot(b.x - x, b.y - y) < 13.5)) {
          potted.add(b)
          continue
        }
        const atPocketX = [27, 200, 373].some((x) => Math.abs(b.x - x) < 16)
        const atPocketY = [27, 193].some((y) => Math.abs(b.y - y) < 16)
        if (!atPocketX) {
          if (b.y < 33 + BALL) [b.y, b.vy] = [33 + BALL, Math.abs(b.vy) * 0.8]
          if (b.y > 187 - BALL) [b.y, b.vy] = [187 - BALL, -Math.abs(b.vy) * 0.8]
        }
        if (!atPocketY) {
          if (b.x < 33 + BALL) [b.x, b.vx] = [33 + BALL, Math.abs(b.vx) * 0.8]
          if (b.x > 367 - BALL) [b.x, b.vx] = [367 - BALL, -Math.abs(b.vx) * 0.8]
        }
        b.x = Math.min(380, Math.max(20, b.x))
        b.y = Math.min(200, Math.max(20, b.y))
      }
      for (let i = 0; i < balls.length; i++)
        for (let j = i + 1; j < balls.length; j++) {
          const a = balls[i]
          const b = balls[j]
          const gap = Math.hypot(b.x - a.x, b.y - a.y) || 1
          if (gap >= 2 * BALL || potted.has(a) || potted.has(b)) continue
          const ux = (b.x - a.x) / gap
          const uy = (b.y - a.y) / gap
          const overlap = (2 * BALL - gap) / 2
          a.x -= ux * overlap
          a.y -= uy * overlap
          b.x += ux * overlap
          b.y += uy * overlap
          const push = ((a.vx - b.vx) * ux + (a.vy - b.vy) * uy) * 0.96
          if (push <= 0) continue
          a.vx -= push * ux
          a.vy -= push * uy
          b.vx += push * ux
          b.vy += push * uy
        }
      for (const b of potted) {
        if (b.color === "white") Object.assign(b, { x: 96, y: 124, vx: 0, vy: 0 })
        else {
          scene.remove(b.mesh)
          balls.splice(balls.indexOf(b), 1)
        }
      }
    }
    moving = balls.some((b) => b.vx || b.vy)
    for (const b of balls) b.mesh.position.set(px(b.x), TOP + BALL * SCALE, pz(b.y))
  }

  function glide(seconds: number) {
    if (!goal) return
    const k = stillness.matches ? 1 : 1 - Math.exp(-5.5 * seconds)
    const turn = Math.atan2(Math.sin(goal.around - at.around), Math.cos(goal.around - at.around)) // the short way round
    at.around += turn * k
    at.up += (goal.up - at.up) * k
    at.distance += (goal.distance - at.distance) * k
    at.fit += (goal.fit - at.fit) * k
    at.target.lerp(goal.target, k)
    if (Math.abs(turn) + Math.abs(goal.up - at.up) + Math.abs(goal.distance - at.distance) < 0.004) goal = null
  }

  function tick(time: number) {
    frame = 0
    const real = last ? (time - last) / 1000 : 0.016
    last = time
    // A phone that cannot keep up gets a less sharp picture instead of a jerky one.
    slowFrames = real > 0.05 ? slowFrames + 1 : 0
    if (slowFrames === 6 && renderer.getPixelRatio() > 1) renderer.setPixelRatio(1)
    const seconds = Math.min(0.033, real)
    glide(seconds)
    if (moving) roll(seconds)
    draw()
    if (goal || moving) wake()
    else last = 0
  }
  function wake() {
    if (!frame) frame = requestAnimationFrame(tick)
  }

  const listeners = new AbortController()
  const on = <K extends keyof HTMLElementEventMap>(type: K, run: (e: HTMLElementEventMap[K]) => void) => canvas.addEventListener(type, run, { signal: listeners.signal })
  on("pointerdown", (e) => {
    drag = { x: e.clientX, y: e.clientY }
    goal = null
    canvas.setPointerCapture(e.pointerId)
  })
  on("pointermove", (e) => {
    if (!drag) return
    at.around -= (e.clientX - drag.x) * 0.008
    at.up = Math.min(1.5, Math.max(0.06, at.up + (e.clientY - drag.y) * 0.006))
    drag = { x: e.clientX, y: e.clientY }
    options.onTurned()
    wake()
  })
  on("pointerup", () => (drag = null))
  on("pointercancel", () => (drag = null))

  const resize = new ResizeObserver(() => {
    const { clientWidth: width, clientHeight: height } = host
    if (!width || !height) return
    renderer.setSize(width, height, false)
    camera.aspect = width / height
    camera.updateProjectionMatrix()
    draw()
  })
  resize.observe(host)

  return {
    view(view) {
      goal = pose(view)
      wake()
    },
    setBalls(inPlay) {
      place(inPlay ? IN_PLAY : RACKED)
      wake()
    },
    practiceShot() {
      if (moving) return
      if (balls.length < 6) place(IN_PLAY)
      const white = balls.find((b) => b.color === "white")!
      const others = balls.filter((b) => b !== white)
      const aim = others[Math.floor(Math.random() * others.length)]
      const angle = Math.atan2(aim.y - white.y, aim.x - white.x) + (Math.random() - 0.5) * 0.04
      const speed = 420 + Math.random() * 160
      white.vx = Math.cos(angle) * speed
      white.vy = Math.sin(angle) * speed
      moving = true
      wake()
    },
    destroy() {
      cancelAnimationFrame(frame)
      frame = -1 // nothing wakes it again
      listeners.abort()
      resize.disconnect()
      scene.traverse((o) => {
        if (!(o instanceof T.Mesh)) return
        o.geometry.dispose()
        for (const m of [o.material].flat() as T.MeshStandardMaterial[]) {
          m.map?.dispose()
          m.dispose()
        }
      })
      reflections.dispose()
      renderer.dispose()
    },
  }
}
