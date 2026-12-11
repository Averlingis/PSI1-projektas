import ProfilePicture from "./ProfilePicture";
import UsernameForm from "./UsernameForm";

// the profile and picture are loaded by App before this page is shown
export default function ProfilePage({
  profile,
  picture,
  language,
  onPictureChange,
  onUsernameChange,
  onChangeLanguage,
  onLogout,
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
            <p><strong>Email:</strong> {profile.email}</p>
          </>
        ) : (
          <p className="auth-error">Could not load your profile details.</p>
        )}
        <p><strong>Language:</strong> {language || "none yet"}</p>
      </div>

      <div className="step-actions">
        <button className="secondary-button" onClick={onChangeLanguage}>
          Change language
        </button>
      </div>

      <div className="profile-actions">
        <button className="secondary-button" onClick={onLogout}>
          Log out
        </button>
        <button className="secondary-button" onClick={onBack}>
          Back
        </button>
      </div>
    </div>
  );
}