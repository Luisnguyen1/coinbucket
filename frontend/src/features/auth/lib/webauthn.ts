import {
  browserSupportsWebAuthn,
  browserSupportsWebAuthnAutofill,
  startAuthentication,
  startRegistration,
} from '@simplewebauthn/browser'

export { browserSupportsWebAuthn, browserSupportsWebAuthnAutofill }

export async function registerPasskey(optionsJSON: unknown): Promise<unknown> {
  try {
    // eslint-disable-next-line @typescript-eslint/no-explicit-any -- library accepts WebAuthn options JSON
    return await startRegistration({ optionsJSON: optionsJSON as any })
  } catch (error) {
    if ((error as { name?: string })?.name === 'NotAllowedError') {
      return null
    }
    throw error
  }
}

export async function authenticatePasskey(optionsJSON: unknown, useBrowserAutofill = false): Promise<unknown> {
  try {
    // eslint-disable-next-line @typescript-eslint/no-explicit-any -- library accepts WebAuthn options JSON
    return await startAuthentication({ optionsJSON: optionsJSON as any, useBrowserAutofill })
  } catch (error) {
    if ((error as { name?: string })?.name === 'NotAllowedError') {
      return null
    }
    throw error
  }
}