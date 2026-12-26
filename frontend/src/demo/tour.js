// The guided walkthrough (FE-7), with driver.js. It crosses pages: when the next step is on another
// page, the tour navigates there and driver.js waits for the step's element to appear.
// driver.js and its CSS are loaded only when the tour starts.

// The top bar differs by screen width: on narrow screens its controls are behind the menu button.
// Picks the element that is on screen now.
const visible = (wide, narrow) => () => {
  const el = document.querySelector(wide)
  return el?.offsetParent ? el : document.querySelector(narrow)
}

const STEPS = [
  {
    page: '/overview',
    element: visible('#tour-health', '#tour-health-compact'),
    popover: {
      title: 'Is the platform healthy?',
      description:
        'The back-end, its database, Prometheus (metrics) and Tempo (traces). Checked every 5 seconds. Grey dashed means unknown, never green.',
    },
  },
  {
    page: '/overview',
    element: '#tour-links',
    popover: {
      title: 'Link and node health',
      description: 'Counts from /api/topology/health. Colours come only from the back-end’s rules (D-015).',
    },
  },
  {
    page: '/overview',
    element: '#tour-path',
    popover: {
      title: 'The path of the calls',
      description: 'Every database call of the watched service crosses these links. Each link shows its live status.',
    },
  },
  {
    page: '/overview',
    element: '#tour-util',
    popover: {
      title: 'Where the pressure is',
      description: 'Utilisation per direction, every 5 seconds. Marks at 80 % (warning) and 95 % (critical).',
    },
  },
  {
    page: '/topology',
    element: '#tour-map',
    popover: {
      title: 'The network',
      description: 'Routers, hosts and links with their capacity. The dots run along the path of the calls. Select a link for its metrics.',
    },
  },
  {
    page: '/traces',
    element: '#tour-trace-status',
    popover: {
      title: 'Inside each call',
      description:
        'Client time, server time and its source. On an idle lab most calls are out_of_bounds: real data, not an error.',
    },
  },
  {
    page: '/incidents',
    element: '#tour-incidents',
    popover: {
      title: 'Problems become incidents',
      description:
        'PathLens opens and closes incidents by itself. Open one to see the ranked suspects, the measured values behind them, and what they affect.',
    },
  },
  {
    page: '/uptime',
    element: '#tour-uptime',
    popover: {
      title: 'Uptime and time to resolve',
      description: 'Uptime from an HTTP probe every second, and the mean time from opened to resolved, with their trend.',
    },
  },
  {
    page: '/sla',
    element: '#tour-sla',
    popover: {
      title: 'The SLA report',
      description: 'One row per day, the total against the target, and a CSV file to share.',
    },
  },
  {
    page: null,
    element: visible('#tour-demo', '#tour-menu'),
    popover: {
      title: 'Demo mode',
      description: 'No lab at hand? Demo mode replays the contract’s example data, clearly marked. Start this tour again any time.',
    },
  },
]

export async function startTour(navigate, pathname) {
  const [{ driver }] = await Promise.all([import('driver.js'), import('driver.js/dist/driver.css')])

  // Move to the page of step `index` (if it has one) before driver.js looks for its element.
  const goTo = (index, move) => {
    const page = STEPS[index]?.page
    if (page && window.location.pathname !== page) navigate(page)
    move()
  }

  const tour = driver({
    showProgress: true,
    progressText: '{{current}} of {{total}}',
    nextBtnText: 'Next',
    prevBtnText: 'Back',
    doneBtnText: 'Done',
    popoverClass: 'pathlens-tour',
    stagePadding: 6,
    stageRadius: 12,
    waitForElement: 5000,
    steps: STEPS.map(({ element, popover }) => ({ element, popover })),
    onNextClick: (_el, _step, { driver: d }) => goTo((d.getActiveIndex() ?? 0) + 1, () => d.moveNext()),
    onPrevClick: (_el, _step, { driver: d }) => goTo((d.getActiveIndex() ?? 0) - 1, () => d.movePrevious()),
  })

  if (pathname !== STEPS[0].page) navigate(STEPS[0].page)
  tour.drive()
}
