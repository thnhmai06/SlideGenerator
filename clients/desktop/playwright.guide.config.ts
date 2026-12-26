import tests from "./playwright.config";

/** Takes the pictures of the user guide: `bun run shots`. Not a test, so CI does not run it. */
export default { ...tests, testMatch: "guide.shots.ts", use: { ...tests.use, actionTimeout: 8_000 } };
