import { initializeApp } from "https://www.gstatic.com/firebasejs/13.4.0/firebase-app.js";
import {
    createUserWithEmailAndPassword,
    getAuth,
    GoogleAuthProvider,
    sendEmailVerification,
    sendPasswordResetEmail,
    signInWithEmailAndPassword,
    signInWithPopup,
    updateProfile
} from "https://www.gstatic.com/firebasejs/13.4.0/firebase-auth.js";

const form = document.getElementById("firebaseAuthForm");
const configElement = document.getElementById("firebaseWebConfig");
const message = document.getElementById("firebaseAuthMessage");
const googleButton = document.getElementById("firebaseGoogleSignIn");
const forgotPasswordButton = document.getElementById("firebaseForgotPassword");

if (form && configElement && message) {
    const firebaseApp = initializeApp(JSON.parse(configElement.textContent));
    const auth = getAuth(firebaseApp);
    const googleProvider = new GoogleAuthProvider();
    const emailInput = document.getElementById("firebaseEmail");

    function showError(error) {
        const messages = {
            "auth/invalid-credential": "The Firebase email or password is incorrect.",
            "auth/email-already-in-use": "That email is already registered with Firebase. Sign in instead.",
            "auth/operation-not-allowed": "This Firebase sign-in method is not enabled for the project.",
            "auth/popup-closed-by-user": "The Google sign-in window was closed before completing sign-in.",
            "auth/weak-password": "Choose a stronger password for your Firebase account.",
            "auth/unauthorized-domain": "This website domain is not authorized in the Firebase project.",
            "auth/invalid-email": "Enter a valid email address."
        };
        message.textContent = error.serverMessage
            ? error.message
            : messages[error.code] || "Firebase sign-in could not be completed. Please try again.";
    }

    async function sendTokenToServer(user) {
        const verificationToken = form.querySelector('input[name="__RequestVerificationToken"]')?.value;
        const response = await fetch(form.dataset.endpoint, {
            method: "POST",
            credentials: "same-origin",
            headers: {
                "Content-Type": "application/json",
                "RequestVerificationToken": verificationToken
            },
            body: JSON.stringify({
                idToken: await user.getIdToken(true),
                returnUrl: form.dataset.returnUrl
            })
        });
        const result = await response.json().catch(() => ({}));
        if (!response.ok) {
            const error = new Error(result.message || "Firebase sign-in could not be completed.");
            error.serverMessage = true;
            throw error;
        }
        window.location.assign(result.redirectUrl);
    }

    function setBusy(isBusy) {
        form.querySelectorAll("button").forEach(button => { button.disabled = isBusy; });
        if (googleButton) googleButton.disabled = isBusy;
        if (isBusy)
            message.textContent = "Connecting to Firebase...";
    }

    forgotPasswordButton?.addEventListener("click", async () => {
        const email = emailInput.value.trim();
        if (!email) {
            message.textContent = "Enter your email address above first.";
            emailInput.focus();
            return;
        }
        if (!emailInput.checkValidity()) {
            emailInput.reportValidity();
            return;
        }

        const resetMessage = "If a Firebase account exists for this address, a password reset email has been sent.";
        setBusy(true);
        try {
            await sendPasswordResetEmail(auth, email);
            message.textContent = resetMessage;
        } catch (error) {
            if (error.code === "auth/user-not-found")
                message.textContent = resetMessage;
            else
                showError(error);
        } finally {
            setBusy(false);
        }
    });

    form.addEventListener("submit", async event => {
        event.preventDefault();
        setBusy(true);
        try {
            const email = document.getElementById("firebaseEmail").value.trim();
            const password = document.getElementById("firebasePassword").value;
            let credential;
            if (form.dataset.mode === "register") {
                credential = await createUserWithEmailAndPassword(auth, email, password);
                const fullName = document.getElementById("firebaseFullName").value.trim();
                if (fullName)
                    await updateProfile(credential.user, { displayName: fullName });
                await sendEmailVerification(credential.user);
                message.textContent = "Account created. Verify your email, then sign in with Firebase.";
                setBusy(false);
                return;
            } else {
                credential = await signInWithEmailAndPassword(auth, email, password);
                if (!credential.user.emailVerified) {
                    await sendEmailVerification(credential.user);
                    message.textContent = "Verify your Firebase email first. A verification email has been sent.";
                    setBusy(false);
                    return;
                }
            }
            await sendTokenToServer(credential.user);
        } catch (error) {
            showError(error);
            setBusy(false);
        }
    });

    googleButton?.addEventListener("click", async () => {
        setBusy(true);
        try {
            const credential = await signInWithPopup(auth, googleProvider);
            await sendTokenToServer(credential.user);
        } catch (error) {
            showError(error);
            setBusy(false);
        }
    });
}
