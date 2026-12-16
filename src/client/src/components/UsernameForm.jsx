import { useState } from "react";
import { changeUsername } from "../api";

// same limit as UsernameRules.MaxLength on the server
const MAX_LENGTH = 30;

// the username in an input with a Save button, the server checks the rules and if it's taken
export default function UsernameForm({ username, onUsernameChange }) {
  const [value, setValue] = useState(username);
  const [error, setError] = useState("");
  const [message, setMessage] = useState("");
  const [saving, setSaving] = useState(false);

  const trimmed = value.trim();
  // the server stores usernames in lowercase
  const unchanged = trimmed.toLowerCase() === username;

  function handleChange(e) {
    setValue(e.target.value);
    setError("");
    setMessage("");
  }

  async function handleSubmit(e) {
    e.preventDefault();
    setError("");
    setMessage("");
    setSaving(true);

    try {
      const data = await changeUsername(trimmed);
      // shows the username the way the server saved it
      setValue(data.username);
      onUsernameChange(data.username);
      setMessage("Username saved.");
    } catch (err) {
      setError(err.message);
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="username-form" onSubmit={handleSubmit} noValidate>
      <label htmlFor="username">Username</label>

      <div className="username-row">
        <input
          id="username"
          type="text"
          value={value}
          maxLength={MAX_LENGTH}
          onChange={handleChange}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "username-error" : undefined}
        />
        <button type="submit" disabled={saving || !trimmed || unchanged}>
          {saving ? "Saving..." : "Save"}
        </button>
      </div>

      {error && (
        <p id="username-error" className="auth-error" role="alert">
          {error}
        </p>
      )}
      {message && (
        <p className="username-saved" role="status">
          {message}
        </p>
      )}
    </form>
  );
}
