import { useEffect } from "react";

const CLOSE_AFTER_MS = 5000;

// small popup in the corner
export default function AchievementPopup({ achievement, onClose }) {
  // closes itself after 5 seconds, a new achievement gets a new popup and a new timer
  useEffect(() => {
    const timer = setTimeout(onClose, CLOSE_AFTER_MS);
    return () => clearTimeout(timer);
  }, [onClose]);

  return (
    <div className="achievement-popup" role="status" aria-live="polite">
      <div>
        <p className="achievement-popup-title">Achievement unlocked</p>
        <p className="achievement-popup-name">{achievement.name}</p>
      </div>
      <button
        type="button"
        className="achievement-popup-close"
        onClick={onClose}
        aria-label="Close"
      >
        ✕
      </button>
    </div>
  );
}