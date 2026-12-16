import ProfilePicture from "./ProfilePicture";
import UsernameForm from "./UsernameForm";
import ProgressSection from "./ProgressSection";

// shows the date in the user's format
function formatDate(isoDate) {
  return new Date(isoDate).toLocaleDateString();
}

// the profile, picture and achievements are loaded by App before this page is shown; the progress section loads its own data when opened
export default function ProfilePage({
  profile,
  picture,
  achievements,
  language,
  onPictureChange,
  onUsernameChange,
  onChangeLanguage,
  onBack,
}) {
  return (
    <div className="profile-page">
      <h2>Your profile</h2>

      <ProfilePicture initialPicture={picture} onPictureChange={onPictureChange} />

      <div className="quiz-detail-info">
        {profile ? (
          <>
            <UsernameForm username={profile.username} onUsernameChange={onUsernameChange} />
            <p>
              <strong>Email:</strong> {profile.email}
            </p>
          </>
        ) : (
          <p className="auth-error">Could not load your profile details.</p>
        )}
        <p>
          <strong>Language:</strong> {language || "none yet"}
        </p>
      </div>

      <div className="step-actions">
        <button className="secondary-button" onClick={onChangeLanguage}>
          Change language
        </button>
      </div>

      <ProgressSection defaultLanguage={language} />

      <section className="achievements">
        <h3>Achievements</h3>

        {achievements ? (
          <ul className="achievement-list">
            {achievements.map((a) => (
              <li
                key={a.achievement}
                className={a.unlockedAt ? "achievement-item" : "achievement-item locked"}
              >
                <p className="achievement-item-name">{a.name}</p>
                <p className="achievement-item-requirement">{a.requirement}</p>
                <p className="achievement-item-status">
                  {a.unlockedAt ? `Unlocked ${formatDate(a.unlockedAt)}` : "Locked"}
                </p>
              </li>
            ))}
          </ul>
        ) : (
          <p className="auth-error">Could not load your achievements.</p>
        )}
      </section>

      <div className="profile-actions">
        <button className="secondary-button" onClick={onBack}>
          Back
        </button>
      </div>
    </div>
  );
}
