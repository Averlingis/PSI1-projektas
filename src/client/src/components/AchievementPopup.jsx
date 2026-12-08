import { useEffect, useState } from "react";

const CLOSE_AFTER_MS = 5000;
// pop-ups unlocked together slide in one after another
const STAGGER_SECONDS = 0.4;

// one popup in the stack in the corner
export default function AchievementPopup({ achievement, index, onClose }) {
  // true while the pop-up plays its leaving animation
  const [leaving, setLeaving] = useState(false);

  // starts leaving after 5 seconds
  useEffect(() => {
    const timer = setTimeout(() => setLeaving(true), CLOSE_AFTER_MS);
    return () => clearTimeout(timer);
  }, []);

  // it is removed from the stack only when the leaving animation has finished
  function handleAnimationEnd() {
    if (leaving) onClose(achievement.achievement);
  }

  return (
    <div
      className={leaving ? "achievement-popup leaving" : "achievement-popup"}
      style={leaving ? undefined : { animationDelay: `${index * STAGGER_SECONDS}s` }}
      onAnimationEnd={handleAnimationEnd}
      role="status"
      aria-live="polite"
    >
      <div>
        <p className="achievement-popup-title">Achievement unlocked</p>
        <p className="achievement-popup-name">{achievement.name}</p>
      </div>
      <button
        type="button"
        className="achievement-popup-close"
        onClick={() => setLeaving(true)}
        aria-label="Close"
      >
        ✕
      </button>
    </div>
  );
}