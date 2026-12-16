import { useEffect, useState } from "react";

const CLOSE_AFTER_MS = 5000;
// pop-ups unlocked together slide in one after another
const STAGGER_SECONDS = 0.4;

// one pop-up in the stack in the corner
export default function AchievementPopup({ achievement, index, onClose }) {
  // the delay is fixed when the pop-up appears, so it doesn't change when others close
  const [delaySeconds] = useState(() => index * STAGGER_SECONDS);
  // true once the slide-in animation has finished and the pop-up can be read
  const [visible, setVisible] = useState(false);
  // true while the pop-up plays its leaving animation
  const [leaving, setLeaving] = useState(false);

  // the 5 seconds start when this pop-up has appeared, so every pop-up is readable
  // for the full time, and they close in the order they appeared
  useEffect(() => {
    if (!visible) return;

    const timer = setTimeout(() => setLeaving(true), CLOSE_AFTER_MS);
    return () => clearTimeout(timer);
  }, [visible]);

  function handleAnimationEnd() {
    if (leaving) {
      // removed from the stack only when the leaving animation has finished
      onClose(achievement.achievement);
    } else {
      setVisible(true);
    }
  }

  return (
    <div
      className={leaving ? "achievement-popup leaving" : "achievement-popup"}
      style={leaving ? undefined : { animationDelay: `${delaySeconds}s` }}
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
