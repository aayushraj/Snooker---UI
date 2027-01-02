type Look = "free" | "playing" | "asked" | "stopping" | "held" | "reserved" | "closed"
type Ball = [color: string, x: number, y: number]

const colors: Record<string, [string, string]> = {
  red: ["#e0503f", "#8f1a12"],
  yellow: ["#ffe066", "#b98d0c"],
  green: ["#3fae6a", "#0d5a30"],
  brown: ["#a86a3c", "#54300f"],
  blue: ["#4f8fe0", "#173f86"],
  pink: ["#f4a9bd", "#b9607a"],
  black: ["#55585a", "#08090a"],
  white: ["#fffdf4", "#c9c0a6"],
}
const edges: Record<Look, string> = { free: "#74c5ff", playing: "#f3f6fd", asked: "#ffb84d", stopping: "#ff8078", held: "#ffb84d", reserved: "#b9a2ff", closed: "#4a556c" }
const pockets = [[27, 27], [200, 21], [373, 27], [27, 193], [200, 199], [373, 193]]

const racked: Ball[] = [["yellow", 102, 142], ["green", 102, 78], ["brown", 102, 110], ["blue", 200, 110], ["pink", 280, 110], ["black", 352, 110]]
for (let row = 0; row < 5; row++) for (let i = 0; i <= row; i++) racked.push(["red", 291 + row * 9.3, 110 + (i - row / 2) * 10.6])

/** Balls in play lie near the cushions, so the time in the middle stays readable. */
const inPlay: Ball[][] = [
  [["red", 66, 58], ["red", 70, 170], ["red", 312, 62], ["red", 338, 150], ["red", 286, 172], ["red", 150, 52], ["blue", 240, 48], ["black", 352, 104], ["pink", 60, 126], ["white", 128, 170], ["yellow", 222, 172]],
  [["red", 62, 70], ["red", 340, 164], ["red", 262, 52], ["pink", 326, 70], ["black", 350, 112], ["yellow", 88, 164], ["white", 186, 172], ["red", 142, 50]],
]

/** A snooker table seen from above. A picture only: the balls do not follow the real game. */
export function FlatTable({ look, seed = 0, className }: { look: Look; seed?: number; className?: string }) {
  const balls = look === "closed" ? [] : look === "playing" || look === "stopping" ? inPlay[seed % inPlay.length] : racked
  return (
    <svg viewBox="0 0 400 220" aria-hidden="true" className={className}>
      <defs>
        <linearGradient id="ft-wood" x2="0" y2="1">
          <stop stopColor="#5a3526" />
          <stop offset=".5" stopColor="#3a1f16" />
          <stop offset="1" stopColor="#1f0f0a" />
        </linearGradient>
        <radialGradient id="ft-cloth" cy=".42" r=".78">
          <stop stopColor="#1c6a4e" />
          <stop offset=".55" stopColor="#0f4a36" />
          <stop offset="1" stopColor="#062a1f" />
        </radialGradient>
        <linearGradient id="ft-cover" x2="1" y2="1">
          <stop stopColor="#3a4150" />
          <stop offset="1" stopColor="#1c212c" />
        </linearGradient>
        <linearGradient id="ft-shine" x2=".75" y2="1">
          <stop stopColor="#fff" stopOpacity=".3" />
          <stop offset=".38" stopColor="#fff" stopOpacity=".05" />
          <stop offset=".39" stopColor="#fff" stopOpacity="0" />
        </linearGradient>
        {Object.entries(colors).map(([name, [light, dark]]) => (
          <radialGradient key={name} id={`ft-${name}`} cx=".36" cy=".3" r=".75">
            <stop stopColor={light} />
            <stop offset="1" stopColor={dark} />
          </radialGradient>
        ))}
      </defs>
      <rect x="1.5" y="1.5" width="397" height="217" rx="17" fill="url(#ft-wood)" stroke={edges[look]} strokeWidth="3" />
      <rect x="22" y="22" width="356" height="176" rx="3" fill="url(#ft-cloth)" />
      <path d="M102 33V187M102 78a32 32 0 0 0 0 64" stroke="#e9f3e6" strokeOpacity=".5" fill="none" />
      <path d="M40 22H187L181 33H51zM213 22H360L349 33H219zM40 198H187L181 187H51zM213 198H360L349 187H219zM22 40V180L33 169V51zM378 40V180L367 169V51z" fill="#0b3b2b" />
      <path d="M51 187H181M219 187H349M33 51V169M367 51V169M51 33H181M219 33H349" stroke="#fff" strokeWidth="1.2" opacity=".3" />
      {pockets.map(([x, y]) => (
        <g key={`${x}-${y}`}>
          <circle cx={x} cy={y} r="12.5" fill="#c29a55" />
          <circle cx={x} cy={y} r="10.5" fill="#050606" />
        </g>
      ))}
      {balls.map(([color, x, y], i) => (
        <g key={i}>
          <ellipse cx={x + 1.5} cy={y + 3} rx="5.4" ry="4.6" fill="#04210f" opacity=".55" />
          <circle cx={x} cy={y} r="5.3" fill={`url(#ft-${color})`} />
        </g>
      ))}
      {look === "closed" && (
        <>
          <path d="M12 14Q200 6 388 14L392 204Q300 212 200 206T8 205Z" fill="url(#ft-cover)" />
          <path d="M80 12Q96 110 74 207M196 9Q182 100 204 206M318 11Q306 120 328 208" stroke="#4c5568" fill="none" strokeWidth="2" />
        </>
      )}
      <rect x="3" y="3" width="394" height="214" rx="16" fill="url(#ft-shine)" />
    </svg>
  )
}
