import { Link, useLocation, useNavigate } from 'react-router-dom'

// D-17 · Pantalla de inicio (raíz del sitio). Presenta el estudio y lleva al consentimiento conservando el
// código del laboratorio (?codigo=…). El acceso del administrador queda como un enlace discreto.
const haySesion = () => { try { return Boolean(sessionStorage.getItem('makoto.sesion')) } catch { return false } }

export default function BienvenidaView() {
  const navegar = useNavigate()
  const { search } = useLocation()
  const continuar = haySesion()

  return (
    <div className="pila">
      {/* D-21: jerarquía clara (antetítulo, título, descripción, datos clave y una sola acción principal) */}
      <section className="tarjeta bienvenida">
        <p className="sobre">Universidad de las Fuerzas Armadas ESPE</p>
        <h1>Efecto del género y la frecuencia vocal en la empatía percibida de un chatbot de apoyo emocional estudiantil</h1>
        <p>
          Queremos saber cómo perciben los estudiantes distintas voces de un asistente de apoyo emocional.
          Escucharás varias respuestas de voz a un mensaje sobre estrés académico y contarás qué te transmitió cada una.
        </p>
        <ul className="datos-estudio">
          <li><strong>≈ 25 min</strong><span>con audífonos o altavoz</span></li>
          <li><strong>Anónimo</strong><span>sin nombre, correo ni cédula</span></li>
          <li><strong>Voluntario</strong><span>puedes salir cuando quieras</span></li>
        </ul>
        {/* D-24: la acción principal queda fija abajo y centrada, visible aunque se desplace la página */}
        <div className="acciones-fijas centradas">
          <button className="principal" onClick={() => navegar(`/estudio${search}`)}>{continuar ? 'Continuar mi participación →' : 'Participar en el estudio →'}</button>
          <p className="nota">Ingeniería en Tecnologías de la Información · Proyecto de titulación</p>
        </div>
      </section>
      <p className="nota centro"><Link to="/admin">Acceso administrador</Link></p>
    </div>
  )
}
