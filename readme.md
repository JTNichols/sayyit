# Sayyit.com..
Like Reddit and X, but users are given left/right scores that allow them to be the only moderators.  
  
No hidden algorithms (or hidden elites) determinine what is seen.  
You can choose to see only left, only right, or a mix of both. A true town square.  
  
## Post API side
Post creation accepts an optional numeric `side`: `-1` for Left, `0` for Middle, or `1` for Right. Omitted values default to Middle; invalid values return HTTP 400. Post creation, detail, and recent-post responses include the stored `side`. This value is distinct from `LeftRightScore`.

The create-post form initially selects a side using the authenticated user's stored score: Left below -0.1, Center (Middle) from -0.1 through 0.1, and Right above 0.1. These thresholds apply directly to the stored -1 to 1 score. Users can change the selection before posting. The form retrieves the score through `GET api/me/score` each time it opens; if retrieval fails, it selects Center and displays a warning.

User and post left/right scores are stored and returned by the API as decimal values from -1 to 1. Multiply by 100 only when displaying a score as a percentage.

Deploy the existing database schema update adding `content.Posts.Side` before deploying an API version that reads or writes it.

Before deploying the normalized user-score schema, verify that all existing `auth.Users.LeftRightScore` values are between -1 and 1; resolve any out-of-range values before deployment. The database project's post-deployment script currently deletes and replaces posts, so review the DACPAC publish plan and do not run that script against data that must be preserved.

## Post Scoring
Posts are scored on a left/right scale based upon responses. If a post receives more left responses, it will be scored more left. If it receives more right responses, it will be scored more right.  
The equation for a post's score is:  
```math  
S_n = \tanh(k \cdot m_n)  \times 100\%
```
S<sub>n</sub> -> the score of a post after *n* responses, as a percentage.  
k -> a constant that determines how quickly the score changes with responses. **Currently set to 0.1**, but this can be adjusted to make the scoring more or less sensitive to responses. A higher k value will make the score change more quickly with each response.
  
m<sub>n</sub> -> the mean score of the post after *n* replies.  
```math   
m_n = \frac{1}{n} \sum_{i=1}^n r_i  
```  
where:
n -> the total number of responses to the post, and
```math
r_i  in  \{-1, +1\} 
```

When S<sub>n</sub> is negative the absolute value is displayed as a left score.  

tanh function produces a score that approaches -1 (left) or 1 (right) asymptotically, creating a 
more nuanced scoring system where posts can be strongly left or right
without being completely one-sided.  
 
### Result
The effect is a score profile looks like the following graph, where the x-axis is the mean score of the post and the y-axis is the final score of the post.  
  ![tanh score shape](~/../images/tanh_score_shape.png)

## User Scoring  
Users recieve a left/right score based on the scores of their posts. 
This allows users to be ranked on a left/right scale based on the content they post:  
>  S<sub>u</sub> = C<sub>u</sub> ​⋅ sign(m<sub>n</sub>) 

Where:  
S<sub>u</sub> -> User Score. This is a combination of a users posts scores and a confidence value based on the number and direction of replies to their posts.
> C<sub>u</sub> = (1−e<sup>-λn</sup>)∣m<sub>n</sub>​|  

C<sub>u</sub> -> Confidence score. This is a value between 0 and 1 that represents how confident we are in the user's score based on the number of posts they have made and the direction of those posts.  

m<sub>n</sub> -> Same as above.  

λ -> a constant that determines how quickly the confidence score increases with the number of posts. 
**Currently set to 0.1**.
### Result
As a user posts more and their posts get more replies, we can be more confident the score accurately reflects reality (though never 100%).
The more a user posts, the better their score will reflect the overall lean of their contributions to the platform.  
**Critically, this means a user can flip from left to right/right to left if they change the content they post.**