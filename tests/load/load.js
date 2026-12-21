import http from 'k6/http';
import { check } from 'k6';
import exec from 'k6/execution';

const baseUrl = __ENV.BASE_URL;
const duration = Number(__ENV.DURATION_SECONDS);
const readRate = Number(__ENV.READ_RATE || 0);
const writeRate = Number(__ENV.WRITE_RATE || 0);
const captchaRunId = __ENV.CAPTCHA_RUN_ID;

const scenarios = {};

const thresholds = {
    checks: ['rate==1'],
    http_req_failed: ['rate==0'],
    dropped_iterations: ['count==0'],
};

function createScenario(rate, functionName) {
    return {
        executor: 'constant-arrival-rate',
        exec: functionName,
        rate,
        timeUnit: '1s',
        duration: `${duration}s`,
        preAllocatedVUs: Math.min(100, Math.max(10, rate * 4)),
        maxVUs: 100,
        gracefulStop: '15s',
    };
}

if (readRate > 0) {
    scenarios.read = createScenario(readRate, 'readComments');

    thresholds['http_req_duration{operation:read}'] = [
        'p(95)<1000',
        'p(99)<2000',
    ];
}

if (writeRate > 0) {
    if (!/^[a-f0-9]{24}$/.test(captchaRunId)) {
        throw new Error('Invalid CAPTCHA run identifier');
    }

    scenarios.write = createScenario(writeRate, 'writeComment');

    thresholds['http_req_duration{operation:write}'] = [
        'p(95)<1000',
        'p(99)<2000',
    ];
}

export const options = {
    scenarios,
    thresholds,
    summaryTrendStats: [
        'avg',
        'min',
        'med',
        'p(90)',
        'p(95)',
        'p(99)',
        'max',
    ],
};

const headers = {
    'Content-Type': 'application/json',
};

const commentsQuery = `
    query GetComments(
        $page: Int!
        $sortBy: CommentSortField!
        $sortDirection: SortDirection!
    ) {
        comments(
            page: $page
            sortBy: $sortBy
            sortDirection: $sortDirection
        ) {
            totalCount
            totalPages
            page
            pageSize
            hasPreviousPage
            hasNextPage
            items {
                id
                parentCommentId
                userName
                email
                homePage
                text
                createdAt
                hasReplies
                attachment {
                    id
                    fileName
                    contentType
                    originalSize
                    processedSize
                    status
                }
            }
        }
    }
`;

function parseJson(response) {
    try {
        return response.json();
    } catch {
        return null;
    }
}

function createCaptchaId(index) {
    const hex =
        captchaRunId +
        index.toString(16).padStart(8, '0');

    return [
        hex.slice(0, 8),
        hex.slice(8, 12),
        hex.slice(12, 16),
        hex.slice(16, 20),
        hex.slice(20),
    ].join('-');
}

export function readComments() {
    const index = exec.scenario.iterationInTest;

    // Most visitors read the first page.
    // A smaller group visits subsequent pages.
    const page = index % 10 === 0
        ? 100 + index % 100
        : index % 5 === 0
            ? 2 + index % 10
            : 1;

    const sortBy = index % 10 === 0
        ? 'USER_NAME'
        : index % 10 === 1
            ? 'EMAIL'
            : 'CREATED_AT';

    const response = http.post(
        `${baseUrl}/graphql`,
        JSON.stringify({
            query: commentsQuery,
            variables: {
                page,
                sortBy,
                sortDirection: 'DESC',
            },
        }),
        {
            headers,
            timeout: '10s',
            tags: {
                operation: 'read',
                name: 'GraphQL comments',
            },
        },
    );

    const body = parseJson(response);

    check(response, {
        'read returns HTTP 200':
            (r) => r.status === 200,
        'read returns valid GraphQL data':
            () => body !== null &&
                !body.errors?.length &&
                Array.isArray(body.data?.comments?.items),
    });
}

export function writeComment() {
    const index = exec.scenario.iterationInTest;
    const userNumber = index % 100000 + 1;

    const request = {
        userName: `LoadUser${userNumber}`,
        email: `loaduser${userNumber}@example.test`,
        homePage: null,
        text: `Load test ${captchaRunId}-${index}`,
        parentCommentId: null,
        captchaId: createCaptchaId(index),
        captchaAnswer: 'ABC234',
    };

    const response = http.post(
        `${baseUrl}/api/comments`,
        JSON.stringify(request),
        {
            headers,
            timeout: '10s',
            tags: {
                operation: 'write',
                name: 'Create comment',
            },
        },
    );

    const body = parseJson(response);

    check(response, {
        'write returns HTTP 201':
            (r) => r.status === 201,
        'write returns persisted comment':
            () => body !== null &&
                Number(body.id) > 0 &&
                body.text === request.text,
    });
}
