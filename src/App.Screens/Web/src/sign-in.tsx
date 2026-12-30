import { mount, type OpenPage } from "./shared/bridge";
import { SignIn, type SignInProps } from "./sign-in/SignIn";

/** Puts sign-in into a place, until someone is signed in. */
export const mountSignIn = (place: HTMLElement, props: SignInProps): OpenPage => mount(place, <SignIn {...props} />);
