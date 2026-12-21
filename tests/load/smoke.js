import http from 'k6/http';
import { check } from 'k6';

const baseUrl = __ENV.BASE_URL;

export const options = {
    vus: 1,
    iterations: 1,
    thresholds: {
        checks: ['rate==1'],
        http_req_failed: ['rate==0'],
    },
};

export default function () {
    const live = http.get(`${baseUrl}/health/live`);

    check(live, {
        'liveness is healthy': (r) => r.status === 200,
    });

    const ready = http.get(`${baseUrl}/health/ready`);

    check(ready, {
        'readiness is healthy': (r) => r.status === 200,
    });

    const response = http.post(
        `${baseUrl}/graphql`,
        JSON.stringify({
            query: `
                query {
                    comments {
                        totalCount
                        pageSize
                        items {
                            id
                        }
                    }
                }
            `,
        }),
        {
            headers: {
                'Content-Type': 'application/json',
            },
        },
    );

    check(response, {
        'GraphQL returns HTTP 200': (r) => r.status === 200,
        'GraphQL returns no errors': (r) => !r.json('errors'),
        'GraphQL returns comments': (r) => !!r.json('data.comments'),
        'GraphQL page size is 25':
            (r) => r.json('data.comments.pageSize') === 25,
    });
}
