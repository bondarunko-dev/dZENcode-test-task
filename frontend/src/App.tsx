import BackendStatus from './components/BackendStatus'
import CommentsPage from './pages/CommentsPage'

import './App.css'
import './styles/comments.css'
import './styles/forms.css'
import './styles/editor.css'
import './styles/captcha.css'
import './styles/responsive.css'

function App() {
  return (
    <main className="app">
      <header className="app-header">
        <div>
          <h1>Comments</h1>
          <p>Threaded comments application</p>
        </div>

        <BackendStatus />
      </header>

      <CommentsPage />
    </main>
  )
}

export default App
