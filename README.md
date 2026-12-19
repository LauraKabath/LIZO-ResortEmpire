# LIZO-ResortEmpire

A 2D isometric mobile resort management game developed by **LIZO Project**.

## Project Information

- **Project:** Resort Empire
- **Team:** LIZO Project
- **Game Engine:** Unity 6.3 LTS (6000.3.26f1)
- **Target Platforms:** Android and iOS
- **Orientation:** Landscape
- **Development Status:** Sprint 5 Completed – MVP Development
- **Current Version:** v0.5.0

## Getting Started

1. Clone the repository.
2. Open Unity Hub.
3. Select **Add project from disk** and choose the cloned project folder.
4. Install or select Unity Editor version `6000.3.26f1`.
5. Open the project in Unity.

## Sprint 1 – Project Setup

- Initial Unity project and GitHub repository setup.
- Isometric grid, island scene, and basic environment.
- Initial building assets and locked areas.
- Camera movement with boundaries.
- Mobile landscape orientation and initial UI setup.

## Sprint 2 – Core Gameplay Integration

- New game initialization and main menu.
- Splash screen with transition to the main menu.
- Guest wave management and state transitions.
- Aggregated guest needs processing and Wave Needs Panel.
- Resort status display through TopBar.
- Building selection and interactive building details.
- Worker assignment, unassignment, and reassignment.
- Worker Allocation UI integrated with the existing worker management system.
- Start Wave button with automatic state updates.
- Mobile landscape UI with SafeArea support.

## Sprint 3 – Extended Gameplay Loop

- Extended gameplay phase transitions and wave progression.
- Configuration of five service buildings and at least eight guest waves.
- Wave Forecast Panel displaying expected needs before starting a wave.
- Collapsible forecast UI with visibility based on game phases.
- Dynamic visibility of guest needs based on unlocked service buildings.
- Purchase and unlocking of Pool and Bungalows using Coins.
- Automatic Worker allocation and activation of new guest needs after building purchases.
- Worker reassignment during active waves.
- Reduced but non-zero service performance for buildings without assigned Workers.
- Service bottleneck detection and recovery status indicators.
- Wave completion rating from 1 to 5 stars.
- Wave completion results and Coins rewards.
- Reward claiming and continuation to subsequent waves.
- Game End Panel after completing the configured wave sequence.

## Sprint 4 – Prototype Completion

- Building upgrades from Level 1 to Level 3, including Coins costs, increased service capacity, Resort Value gains, and updated building visuals.
- Upgrade Suggestion Panel recommending capacity improvements when a significant capacity bottleneck is detected.
- Persistent Save/Load system covering resort progression, resources, building levels, Worker assignments, and wave states.
- Automatic saving of gameplay progress, including support for restoring paused waves and continuing completed sessions.
- Updated Wave Needs Panel with per-need progress bars, bottleneck causes (`No Worker` and `Low Capacity`), recovery indicators, Worker management shortcuts, and Energy boost controls.
- Energy boosts that temporarily increase service speed during active waves.
- Refined building visuals and UI presentation, including clearer building pop-ups and contextual panel visibility.
- Guest boat arrival and departure animations integrated with wave progression.
- Improved mobile UI behavior, SafeArea handling, and contextual information in the TopBar.
- Final wave completion flow and persistent Game End Panel.

**Note:** Version `v0.4.0` represents the completed course prototype. Additional gameplay systems planned for the MVP are not included in this release.

## Sprint 5 – MVP Foundations and VIP Systems

- Hiring additional Workers using Coins, including progressive hiring costs, Worker limits based on available building slots, and validation of available resources.
- Hiring five building-specific Managers using Coins to permanently improve the service performance of their respective buildings without occupying Worker slots.
- Hiring Butler and Captain Specialists for VIP preparation without assigning them to regular service buildings or occupying Worker slots.
- Dedicated Worker hiring and Management UI, including separate Managers and Specialists sections with prices and hiring status.
- Materials as wave rewards based on wave ratings, with resource balances displayed in the TopBar and Materials included in the Wave Complete rewards.
- Materials cost and affordability validation for future Level 4 and Level 5 building upgrades, including protection against resource deduction when an upgrade cannot be purchased.
- Four VIP guest types: Travel Blogger, Wedding Couple, Investor, and Influencer, with offers becoming available after claiming rewards from Waves 1, 3, 5, and 7 respectively.
- VIP offer preview with three regular requests and one bonus request, including the ability to accept, postpone, or decline a visit without blocking regular guest waves.
- Guest Request Board displaying accepted VIP requests, their states, required Materials, and staff or building requirements.
- VIP request readiness based on available Materials, with missing Managers, Specialists, or buildings recorded as quality-related conditions rather than blocking requirements.
- VIP request state tracking (MISSING, READY, IN_PROGRESS, and COMPLETED) and bonus request unlocking logic after completing all three regular requests.
- Responsive VIP Offer Panel and Guest Request Board with SafeArea support and navigation between available offers and accepted VIP visits.
- Extended Save/Load support for recruited staff, Materials, VIP offer decisions, and VIP request states.
- Background music integrated into the main menu and gameplay, with scene-based track switching and offline playback.

**Note:** Version `v0.5.0` extends the completed prototype with foundational MVP systems. Level 4 and Level 5 building content is not yet available in normal gameplay. Materials cost validation for these levels is implemented. VIP request execution, timers, Energy usage, quality evaluation, and reward claiming remain planned for subsequent development.

## Testing

Testing is performed continuously throughout development to verify individual features and their integration.

### Sprint 2

The team performed:

- Functional testing of guest wave management and state transitions.
- Verification of aggregated guest needs processing.
- Worker assignment, unassignment, and reassignment tests.
- Validation of worker assignment persistence between waves.
- Building interaction and UI functionality testing.
- UI layout testing on multiple mobile device resolutions using Unity Device Simulator.
- Automated smoke tests for selected gameplay systems.
- Integration testing in the main game scene.

### Sprint 3

During Sprint 3, the team performed:

- Functional testing of wave progression, game phase transitions, and completion of the configured wave sequence.
- Verification of Wave Forecast visibility, expected guest needs, and updates after building purchases.
- Testing of Pool and Bungalows purchases, including unlock conditions, Coins deduction, and building state updates.
- Verification of Worker reassignment, service performance, and bottleneck detection.
- Testing of wave completion ratings and Coins reward calculation.
- Verification of reward claiming, prevention of duplicate rewards, and continuation to subsequent waves.
- Testing of Wave Complete and Game End Panel functionality.
- Integration testing of the extended gameplay loop in the main game scene.

### Sprint 4 – Prototype Release Validation

The team performed:

- End-to-end smoke testing of the prototype gameplay loop: **14/14 scenarios passed**.
- Verification of new game initialization, wave preparation, forecasting, Worker allocation, and all eight guest waves.
- Testing of building upgrades, Pool and Bungalows unlocks, Coins spending, rewards, and progression persistence.
- Validation of Save/Load across gameplay phases, including restoring the final Game End Panel.
- Verification of guest boat arrival and departure behavior, including consecutive waves and pause/resume interactions.
- Testing of Wave Needs Panel progress, bottleneck and recovery indicators, Worker management, and Energy boosts.
- Verification that Upgrade Suggestions appear for meaningful capacity bottlenecks and support both immediate upgrading and dismissal.
- Additional UI checks for building purchase restrictions and modal text display.
- Manual gameplay balance checks against prototype rules WR7 and WR8, using selected passive and fully upgraded wave scenarios.

The prototype has completed release smoke testing. Full MVP testing remains outside the scope of version `v0.4.0`.

### Sprint 5 – MVP Foundations Validation

The team performed:

- Functional and automated smoke testing of Worker hiring, including hiring costs, Worker limits, available building slots, and prevention of invalid purchases.
- Verification of Manager and Specialist hiring, building-specific Manager performance improvements, and staff persistence through Save/Load.
- Testing of Materials rewards, balance display, resource spending, Level 4 and Level 5 upgrade cost validation, and protection against invalid transactions.
- Verification of VIP offer availability after the configured wave milestones, offer previews, and Accept, Maybe Later, and Decline decisions.
- Testing of accepted VIP request management, Materials-based readiness, soft staff and building requirements, and bonus request unlocking logic.
- Verification of VIP data persistence, responsive panel layouts in Unity Device Simulator, and compatibility with regular wave progression and Worker allocation.
- Verification of background music playback in the main menu and during gameplay.
- Automated VIP smoke testing covering data models, offer decisions, request states, and UI presentation.
- Integration and regression testing of existing gameplay functionality.

All Sprint 5 smoke tests and acceptance tests passed. VIP request execution and subsequent VIP reward mechanics remain outside the scope of this release.

## Development

Team members should work on separate branches and submit their changes through Pull Requests.

## Assets & Attribution

The visual assets used in Resort Empire are generated using **OpenAI's ChatGPT** and prepared for integration into Unity by **LIZO Project**.

The project is currently developed for non-commercial educational purposes. AI-generated visual assets are used in accordance with [OpenAI's Terms of Use](https://openai.com/policies/terms-of-use/) and applicable copyright laws.

### Music Assets

The background music used in Resort Empire was obtained from **Pixabay** under the [Pixabay Content License](https://pixabay.com/service/license-summary/).

| File | Track | Author | Source |
|---|---|---|---|
| `MainMenu_Theme.mp3` | Tropical House | lvymusic | [Pixabay](https://pixabay.com/music/soft-house-tropical-house-121742/) |
| `Gameplay_Theme.mp3` | a gangster into hawai 110 | 17132017 | [Pixabay](https://pixabay.com/music/island-a-gangster-into-hawai-110-209266/) |

Both tracks were downloaded on December 9, 2026, and are integrated into the Unity project for offline playback.

The Pixabay Content License permits using music as part of a larger creative work, including games, subject to its license restrictions. Standalone redistribution of the original audio files is not permitted.

License references:
- [Pixabay Content License – Summary](https://pixabay.com/service/license-summary/)
- [Pixabay Terms of Service](https://pixabay.com/service/terms/)

License information and source pages were documented by the contributor at the time of download.

Any additional third-party assets will be documented with their respective sources and license conditions.

## Git Workflow

The Resort Empire project follows the **classic GitFlow branching model**.

- `main` – stable releases of the project.
- `develop` – main integration branch for ongoing development.
- `feature/*` – individual feature and task development, branched from and merged into `develop`.
- `release/*` – preparation of new releases.
- `hotfix/*` – urgent fixes for released versions.

All new development work is integrated into `develop` through Pull Requests and code review.

### GitFlow Adoption

During the initial phase of Sprint 1, the team used feature branches and Pull Requests targeting `main`.

On **October 19, 2026**, following the clarification of the required branching methodology, the team transitioned to classic GitFlow. The `develop` branch was created from the existing `main` branch, configured as the default branch, and the updated workflow was communicated to all team members.

Previous Pull Requests and commits have been preserved to maintain a transparent project history. All subsequent development follows the GitFlow branching model.

For detailed instructions, see [GitFlow Guide](GITFLOW_GUIDE.md).
