import { useEffect, useRef, useState } from "react";
import "./styles.css";

// Configura en .env:  VITE_API_URL=http://localhost:8000   VITE_API_KEY=cambia-esto
const API = import.meta.env.VITE_API_URL ?? "http://localhost:8000";
const KEY = import.meta.env.VITE_API_KEY ?? "";
const authHeaders = KEY ? { "X-API-Key": KEY } : {};
// D-15: la API ya no acepta la clave en la URL (?key=). Los audios se descargan con la cabecera
// X-API-Key y se reproducen desde un objeto local (blob). Esta interfaz es solo para pruebas en su PC:
// en Makoto, la pantalla A5 llama a Makoto y la clave nunca llega al navegador.
function AudioApi({ path, autoPlay = false, descargar = false }) {
  const [url, setUrl] = useState(null);
  const [err, setErr] = useState("");
  useEffect(() => {
    let vivo = true, creada = null;
    fetch(`${API}${path}`, { headers: authHeaders })
      .then((r) => (r.ok ? r.blob() : Promise.reject(new Error(`Error ${r.status}`))))
      .then((b) => { if (vivo) { creada = URL.createObjectURL(b); setUrl(creada); } })
      .catch((e) => vivo && setErr(e.message));
    return () => { vivo = false; if (creada) URL.revokeObjectURL(creada); };
  }, [path]);
  if (err) return <small className="err">No se pudo cargar el audio: {err}</small>;
  if (!url) return <small>Cargando audio…</small>;
  return (
    <>
      <audio controls autoPlay={autoPlay} src={url} />
      {descargar && <p><a href={url} download="voz.wav">Descargar WAV</a></p>}
    </>
  );
}

async function api(path, opts = {}) {
  const r = await fetch(`${API}${path}`, { ...opts, headers: { ...authHeaders, ...opts.headers } });
  if (!r.ok) {
    const body = await r.json().catch(() => ({}));
    throw new Error(typeof body.detail === "string" ? body.detail : `Error ${r.status}`);
  }
  return r.json();
}

async function waitJob(id, onTick) {
  for (;;) {
    const j = await api(`/api/jobs/${id}`);
    onTick?.(j);
    if (j.status === "done") return j.result;
    if (j.status === "error") throw new Error(j.error || "El proceso falló");
    await new Promise((r) => setTimeout(r, 1500));
  }
}

const fmt = (sec) => {
  const s = Math.round(sec);
  if (s >= 3600) return `${Math.floor(s / 3600)} h ${Math.round((s % 3600) / 60)} min`;
  if (s >= 60) return `${Math.floor(s / 60)} min ${String(s % 60).padStart(2, "0")} s`;
  return `${s} s`;
};

/* Barra de avance con tiempo restante estimado (viene de la API) */
function Progress({ job }) {
  return (
    <div className="progress" role="status">
      <div className="bar" role="progressbar" aria-valuenow={job.progress} aria-valuemin="0" aria-valuemax="100">
        <i style={{ width: `${job.progress}%` }} />
      </div>
      <p className="msg">
        {job.stage} {job.progress} % · {job.eta != null ? `quedan ~${fmt(job.eta)}` : "calculando tiempo restante…"} · transcurrido {fmt(job.elapsed)}
      </p>
    </div>
  );
}

const LANGS = [["es", "Español"], ["en", "English"], ["pt", "Português"], ["fr", "Français"], ["de", "Deutsch"], ["it", "Italiano"]];

/* Forma de onda del archivo elegido, dibujada en el navegador */
function Wave({ file }) {
  const ref = useRef(null);
  useEffect(() => {
    const c = ref.current;
    if (!c) return;
    const g = c.getContext("2d");
    g.clearRect(0, 0, c.width, c.height);
    if (!file) return;
    let dead = false;
    (async () => {
      try {
        const ac = new AudioContext();
        const buf = await ac.decodeAudioData(await file.arrayBuffer());
        ac.close();
        if (dead) return;
        const data = buf.getChannelData(0);
        const bars = 110, step = Math.floor(data.length / bars), w = c.width / bars;
        g.fillStyle = getComputedStyle(document.documentElement).getPropertyValue("--signal");
        for (let i = 0; i < bars; i++) {
          let peak = 0;
          for (let j = 0; j < step; j += 40) peak = Math.max(peak, Math.abs(data[i * step + j] || 0));
          const h = Math.max(3, peak * c.height * 0.95);
          g.fillRect(i * w + 1, (c.height - h) / 2, w - 3, h);
        }
      } catch { /* algunos vídeos no se pueden previsualizar: se procesan igual en el servidor */ }
    })();
    return () => { dead = true; };
  }, [file]);
  return <canvas ref={ref} className="wave" width="880" height="120" aria-hidden="true" />;
}

function Voices({ voices, refresh }) {
  const [file, setFile] = useState(null);
  const [name, setName] = useState("");
  const [consent, setConsent] = useState(false);
  const [isolate, setIsolate] = useState(true);
  const [origin, setOrigin] = useState(""); // D-15: de dónde sale la muestra (trazabilidad para la tesis)
  const [over, setOver] = useState(false);
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState("");
  const [err, setErr] = useState("");
  const input = useRef(null);
  const [job, setJob] = useState(null);

  const pick = (f) => {
    if (!f) return;
    setFile(f); setName((n) => n || f.name.replace(/\.[^.]+$/, "")); setErr(""); setMsg("");
  };

  async function submit() {
    setBusy(true); setErr(""); setJob(null); setMsg("Subiendo archivo…");
    try {
      const fd = new FormData();
      fd.append("file", file); fd.append("name", name); fd.append("consent", consent); fd.append("isolate", isolate); fd.append("origin", origin);
      const { job_id } = await api("/api/voices", { method: "POST", body: fd });
      await waitJob(job_id, setJob);
      setMsg("Voz guardada. Ya puedes usarla en «Generar audio».");
      setFile(null); setName(""); setOrigin(""); setConsent(false); refresh();
    } catch (e) { setErr(e.message); setMsg(""); } finally { setBusy(false); }
  }

  async function remove(id) {
    await api(`/api/voices/${id}`, { method: "DELETE" }).catch((e) => setErr(e.message));
    refresh();
  }

  return (
    <div className="grid two">
      <section>
        <div
          className={`drop ${over ? "over" : ""}`} role="button" tabIndex={0}
          onClick={() => input.current.click()}
          onKeyDown={(e) => (e.key === "Enter" || e.key === " ") && input.current.click()}
          onDragOver={(e) => { e.preventDefault(); setOver(true); }}
          onDragLeave={() => setOver(false)}
          onDrop={(e) => { e.preventDefault(); setOver(false); pick(e.dataTransfer.files[0]); }}
        >
          <h2>{file ? file.name : "Arrastra un vídeo o un audio"}</h2>
          <p>{file ? "Pulsa para cambiar el archivo" : "MP4, MOV, MP3, WAV, M4A… Con 30 s a 2 min de voz clara funciona mejor."}</p>
          <Wave file={file} />
          <input ref={input} type="file" accept="audio/*,video/*" hidden onChange={(e) => pick(e.target.files[0])} />
        </div>

        {file && (
          <>
            <div className="field">
              <label htmlFor="vname">Nombre de la voz</label>
              <input id="vname" type="text" value={name} maxLength={80} onChange={(e) => setName(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="vorig">Origen de la muestra</label>
              <input id="vorig" type="text" value={origin} maxLength={300} placeholder="p. ej. video de YouTube (canal, título, minuto) o grabación propia"
                onChange={(e) => setOrigin(e.target.value)} />
            </div>
            <label className="check">
              <input type="checkbox" checked={isolate} onChange={(e) => setIsolate(e.target.checked)} />
              Quitar música y ruido de fondo (más lento, mejor calidad)
            </label>
            <label className="check">
              <input type="checkbox" checked={consent} onChange={(e) => setConsent(e.target.checked)} />
              Confirmo que tengo permiso de la persona para usar y clonar esta voz.
            </label>
            <button className="btn" disabled={busy || !consent || !name.trim()} onClick={submit}>
              {busy ? "Procesando…" : "Extraer y guardar voz"}
            </button>
          </>
        )}
        {busy && job ? <Progress job={job} /> : msg && <p className="msg" role="status">{busy && <span className="spin" />}{msg}</p>}
        {err && <p className="msg err" role="alert">{err}</p>}
      </section>

      <section className="lib">
        <h2>Tus voces</h2>
        {voices.length === 0 && <p className="empty">Aún no hay voces. Sube un archivo para crear la primera.</p>}
        {voices.map((v) => (
          <div className="voice" key={v.id}>
            <div><b>{v.name}</b><br /><small>{v.duration} s de muestra</small></div>
            <button className="link" onClick={() => remove(v.id)}>Eliminar</button>
            <AudioApi path={`/api/voices/${v.id}/sample`} />
          </div>
        ))}
      </section>
    </div>
  );
}

function Speak({ voices, goVoices }) {
  const [voice, setVoice] = useState("");
  const [lang, setLang] = useState("es");
  const [text, setText] = useState("");
  const [speed, setSpeed] = useState(1); // D-15: velocidad (iguala la duración con las otras voces)
  const [seed, setSeed] = useState(42);  // D-15: misma semilla = mismo audio
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState("");
  const [err, setErr] = useState("");
  const [audio, setAudio] = useState(null);
  const [job, setJob] = useState(null);

  // D-15: la voz elegida se deriva en el render (sin setState dentro de un efecto, regla react-hooks)
  const voz = voice || voices[0]?.id || "";

  async function generate() {
    setBusy(true); setErr(""); setAudio(null); setJob(null); setMsg("Preparando…");
    try {
      const { job_id } = await api("/api/speech", {
        method: "POST", headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ voice_id: voz, text, language: lang, speed, seed }),
      });
      const r = await waitJob(job_id, setJob);
      setAudio(r.audio_url); setMsg("");
    } catch (e) { setErr(e.message); setMsg(""); } finally { setBusy(false); }
  }

  if (voices.length === 0)
    return (
      <section className="narrow">
        <h2>Primero necesitas una voz</h2>
        <p className="empty">Sube un vídeo o un audio para extraer una voz y poder usarla aquí.</p>
        <button className="btn" onClick={goVoices}>Crear una voz</button>
      </section>
    );

  return (
    <section className="narrow">
      <div className="row">
        <div className="field">
          <label htmlFor="v">Voz</label>
          <select id="v" value={voz} onChange={(e) => setVoice(e.target.value)}>
            {voices.map((v) => <option key={v.id} value={v.id}>{v.name}</option>)}
          </select>
        </div>
        <div className="field">
          <label htmlFor="l">Idioma del texto</label>
          <select id="l" value={lang} onChange={(e) => setLang(e.target.value)}>
            {LANGS.map(([c, n]) => <option key={c} value={c}>{n}</option>)}
          </select>
        </div>
      </div>
      <div className="row">
        <div className="field">
          <label htmlFor="sp">Velocidad: {speed.toFixed(2)}×</label>
          <input id="sp" type="range" min="0.8" max="1.2" step="0.01" value={speed} onChange={(e) => setSpeed(Number(e.target.value))} />
        </div>
        <div className="field">
          <label htmlFor="sd">Semilla</label>
          <input id="sd" type="number" min="0" value={seed} onChange={(e) => setSeed(Math.max(0, Math.trunc(Number(e.target.value) || 0)))} />
        </div>
      </div>
      <div className="field">
        <label htmlFor="t">Guion o frase</label>
        <textarea id="t" value={text} maxLength={5000} onChange={(e) => setText(e.target.value)}
          placeholder="Escribe o pega aquí lo que quieres que diga la voz." />
        <small className="count">{text.length} / 5000</small>
      </div>
      <button className="btn" disabled={busy || !text.trim() || !voz} onClick={generate}>
        {busy ? "Generando…" : "Generar audio"}
      </button>
      {busy && job ? <Progress job={job} /> : msg && <p className="msg" role="status">{busy && <span className="spin" />}{msg}</p>}
      {err && <p className="msg err" role="alert">{err}</p>}
      {audio && (
        <div className="result">
          <AudioApi path={audio} autoPlay descargar />
        </div>
      )}
    </section>
  );
}

export default function App() {
  const [tab, setTab] = useState("voices");
  const [voices, setVoices] = useState([]);
  const refresh = () => api("/api/voices").then(setVoices).catch(() => {});
  useEffect(() => { refresh(); }, []);

  return (
    <main className="app">
      <header className="top">
        <div className="brand">Voice Studio</div>
        <div className="tabs" role="tablist">
          {[["voices", "Mis voces"], ["speak", "Generar audio"]].map(([id, label]) => (
            <button key={id} role="tab" aria-selected={tab === id} onClick={() => setTab(id)}>{label}</button>
          ))}
        </div>
      </header>
      {tab === "voices"
        ? <Voices voices={voices} refresh={refresh} />
        : <Speak voices={voices} goVoices={() => setTab("voices")} />}
    </main>
  );
}