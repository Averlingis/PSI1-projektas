import { useRef, useState } from "react";
import { getLanguages, getStats } from "../api";

// "X of Y answered correctly (Z%)" or "Not enough data" for one category
function statsText(stats) {
  if (!stats.hasEnoughData) {
    return "Not enough data";
  }
  return `${stats.correct} of ${stats.answered} answered correctly (${Math.round(stats.accuracy * 100)}%)`;
}

// the user's statistics for each category, shown with the "Your progress" button
export default function ProgressSection({ defaultLanguage }) {
  const [open, setOpen] = useState(false);
  const [language, setLanguage] = useState(defaultLanguage ?? "");
  const [languages, setLanguages] = useState([]);
  const [stats, setStats] = useState(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  // counts the requests, so an older answer can't replace a newer one
  // when the language is changed quickly
  const latestRequest = useRef(0);

  async function loadStats(lang) {
    const request = ++latestRequest.current;
    setLoading(true);
    setError("");

    try {
      const data = await getStats(lang);
      if (request === latestRequest.current) setStats(data);
    } catch (err) {
      if (request === latestRequest.current) {
        setStats(null);
        setError(err.message);
      }
    } finally {
      if (request === latestRequest.current) setLoading(false);
    }
  }

  // the statistics are loaded every time the section is opened, so they are up to date
  function handleToggle() {
    if (open) {
      setOpen(false);
      return;
    }

    setOpen(true);
    loadStats(language);

    if (languages.length === 0) {
      getLanguages()
        .then(setLanguages)
        .catch(() => {});
    }
  }

  function handleLanguageChange(e) {
    setLanguage(e.target.value);
    loadStats(e.target.value);
  }

  // until the list is loaded, the select still shows the current language
  const languageOptions = languages.length > 0 ? languages : [language];

  return (
    <section className="progress">
      <button
        type="button"
        className="secondary-button"
        onClick={handleToggle}
        aria-expanded={open}
        aria-controls="progress-panel"
      >
        Your progress
      </button>

      {open && (
        <div id="progress-panel" className="progress-panel">
          <label className="progress-language">
            Language
            <select value={language} onChange={handleLanguageChange}>
              {languageOptions.map((lang) => (
                <option key={lang} value={lang}>
                  {lang}
                </option>
              ))}
            </select>
          </label>

          {loading && <p>Loading your progress...</p>}

          {error && <p className="auth-error">{error}</p>}

          {stats && !loading && (
            <>
              {(stats.strongest || stats.weakest) && (
                <div className="progress-summary">
                  {stats.strongest && (
                    <p>
                      Strongest: <strong>{stats.strongest}</strong>
                    </p>
                  )}
                  {stats.weakest && (
                    <p>
                      Weakest: <strong>{stats.weakest}</strong>
                    </p>
                  )}
                </div>
              )}

              <ul className="progress-list">
                {stats.categories.map((c) => (
                  <li key={c.category} className="progress-item">
                    <span className="progress-category">{c.category}</span>
                    <span className={c.hasEnoughData ? "progress-value" : "progress-value no-data"}>
                      {statsText(c)}
                    </span>
                  </li>
                ))}
              </ul>
            </>
          )}
        </div>
      )}
    </section>
  );
}
